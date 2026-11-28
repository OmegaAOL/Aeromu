using System.Collections.Concurrent;
using System.Collections.Specialized;
using System.Diagnostics;
using System.Reflection;
using Aeromu.Plugins;
using Yggdrasil;
using Yggdrasil.Bottles;
using Yggdrasil.Enumerations;
using Yggdrasil.Models;

namespace Aeromu.Yggdrasil
{
    public sealed class DiscordClient : BaseDiscordClient, IDisposable
    {
        private readonly DiscordConfiguration _configuration;
        private readonly ICore _core;
        private readonly ICall? _call;
        private readonly ICaptcha? _captcha;
        private readonly Dictionary<string, DiscordUser> _users = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, DiscordChannel> _conversationsByIdentifier = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, DiscordGuild> _serversByIdentifier = new(StringComparer.OrdinalIgnoreCase);
        private bool _disposed;

        public ICore Core => _core;
        public ICall? Call => _call;
        public DiscordConfiguration Configuration => _configuration;
        public DiscordUser CurrentUser { get; private set; } = new DiscordUser();
        public Dictionary<ulong, DiscordGuild> Guilds { get; } = new();
        public Dictionary<ulong, DiscordChannel> PrivateChannels { get; } = new();
        public Dictionary<ulong, DiscordRelationship> Relationships { get; } = new();
        public Dictionary<ulong, DiscordChannel> Conversations { get; } = new();
        public string UserSettingsProto { get; private set; } = "";
        public bool IsConnected { get; private set; }

        public event AsyncEventHandler<DiscordClient, ReadyEventArgs>? Ready;
        public event AsyncEventHandler<DiscordClient, MessageCreateEventArgs>? MessageCreated;
        public event AsyncEventHandler<DiscordClient, MessageDeleteEventArgs>? MessageDeleted;
        public event AsyncEventHandler<DiscordClient, MessageUpdateEventArgs>? MessageUpdated;
        public event AsyncEventHandler<DiscordClient, TypingStartEventArgs>? TypingStarted;
        public event AsyncEventHandler<DiscordClient, ChannelCreateEventArgs>? ChannelCreated;
        public event AsyncEventHandler<DiscordClient, ChannelDeleteEventArgs>? ChannelDeleted;
        public event AsyncEventHandler<DiscordClient, ChannelUpdateEventArgs>? ChannelUpdated;
        public event AsyncEventHandler<DiscordClient, PresenceUpdateEventArgs>? PresenceUpdated;
        public event AsyncEventHandler<DiscordClient, VoiceStateUpdateEventArgs>? VoiceStateUpdated;
        public event AsyncEventHandler<DiscordClient, CaptchaRequestEventArgs>? CaptchaRequested;
        public event AsyncEventHandler<DiscordClient, UserSettingsProtoUpdateEventArgs>? UserSettingsProtoUpdated;

        public DiscordClient(DiscordConfiguration configuration)
        {
            _configuration = configuration ?? new DiscordConfiguration();

            if (PluginManager.Plugins.Length == 0)
                PluginManager.Load();

            ICore? plugin = null;
            if (!string.IsNullOrWhiteSpace(_configuration.PluginInternalName))
                plugin = PluginManager.Plugins.FirstOrDefault(candidate =>
                    string.Equals(candidate.InternalName, _configuration.PluginInternalName, StringComparison.OrdinalIgnoreCase));

            plugin ??= PluginManager.Plugin;

            if (plugin is null)
                throw new InvalidOperationException("No Yggdrasil protocol plugins were found in the Plugins directory.");

            _core = plugin;
            _call = plugin as ICall;
            _captcha = plugin as ICaptcha;

            _core.MessageTube += OnMessageTube;
            _core.ListTube += OnListTube;
            _core.TypingUsersList.CollectionChanged += OnTypingUsersChanged;

            if (_captcha is not null)
                _captcha.CaptchaSolver = HandleCaptcha;
        }

        public async Task ConnectAsync(UserStatus? status = null)
        {
            string username = _configuration.Username ?? "";
            string password = string.IsNullOrEmpty(_configuration.Password) ? _configuration.Token : _configuration.Password;

            if (string.IsNullOrWhiteSpace(username) && string.IsNullOrWhiteSpace(password))
                throw new UnauthorizedException("No credentials were supplied.");

            LoginResult result = await _core
                .Authenticate(_configuration.AuthenticationMethod, username, password)
                .ConfigureAwait(false);

            await HandleLoginResult(result, status).ConfigureAwait(false);
        }

        public async Task SubmitTwoFactorAsync(string code, UserStatus? status = null)
        {
            LoginResult result = await _core.AuthenticateTwoFA(code ?? "").ConfigureAwait(false);
            await HandleLoginResult(result, status).ConfigureAwait(false);
        }

        public Task<string> GetQRCodeAsync() => _core.GetQRCode();

        private async Task HandleLoginResult(LoginResult result, UserStatus? status)
        {
            switch (result)
            {
                case LoginResult.Success:
                    break;
                case LoginResult.TwoFARequired:
                    throw new TwoFactorRequiredException("Two-factor authentication is required.");
                case LoginResult.UnsupportedAuthType:
                    throw new BadRequestException("The selected protocol does not support this authentication method.");
                default:
                    throw new UnauthorizedException("Authentication failed.");
            }

            MethodInfo? startClient = _core.GetType().GetMethod("StartClient", Type.EmptyTypes);
            if (startClient is not null)
            {
                object? task = startClient.Invoke(_core, null);
                if (task is Task startTask)
                    await startTask.ConfigureAwait(false);
            }

            await LoadCachesAsync().ConfigureAwait(false);

            UserStatus initialStatus = status ?? UserStatus.Online;
            try
            {
                await _core.SetConnectionStatus(initialStatus.ToYggdrasil()).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[ProtocolClient] Failed to set connection status: {ex}");
            }
            CurrentUser.Presence = new DiscordPresence { Status = initialStatus };
            IsConnected = true;

            if (Ready is not null)
                await Ready(this, new ReadyEventArgs()).ConfigureAwait(false);
        }

        public async Task DisconnectAsync(int code = 1000)
        {
            await Task.CompletedTask.ConfigureAwait(false);
            IsConnected = false;
        }

        public async Task UpdateStatusAsync(UserStatus? userStatus = null)
        {
            UserStatus status = userStatus ?? UserStatus.Online;
            try
            {
                await _core.SetConnectionStatus(status.ToYggdrasil()).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[ProtocolClient] Failed to set connection status: {ex}");
            }
            CurrentUser.Presence = new DiscordPresence { Status = status };
        }

        public Task SetMoodAsync(string status) => _core.SetMood(status ?? "");

        public Task UpdateBannerColorAsync(int color)
        {
            CurrentUser.BannerColor = new DiscordColor(color);
            return Task.CompletedTask;
        }

        public Task UpdateUserSettingsProto(string proto)
        {
            UserSettingsProto = proto ?? "";
            return Task.CompletedTask;
        }

        public Task SyncGuildsAsync(params DiscordGuild[] servers) => Task.CompletedTask;

        public DiscordUser? GetCurrentUser() => CurrentUser;

        public UserStatus GetCurrentUserStatus()
            => CurrentUser.Presence?.Status ?? UserStatus.Offline;

        public bool TryGetCachedUser(ulong id, out DiscordUser user)
        {
            user = _users.Values.FirstOrDefault(candidate => candidate.Id == id) ?? new DiscordUser();
            return user.Id != 0;
        }

        public bool TryGetCachedChannel(ulong id, out DiscordChannel channel)
        {
            if (Conversations.TryGetValue(id, out DiscordChannel? found))
            {
                channel = found;
                return true;
            }

            channel = new DiscordChannel { Id = id, Client = this };
            return false;
        }

        public bool TryGetCachedGuild(ulong id, out DiscordGuild guild)
        {
            if (Guilds.TryGetValue(id, out DiscordGuild? found))
            {
                guild = found;
                return true;
            }

            guild = new DiscordGuild { Id = id };
            return false;
        }

        public Task<DiscordChannel> GetChannelAsync(ulong id)
        {
            if (Conversations.TryGetValue(id, out DiscordChannel? found))
                return Task.FromResult(found);

            return Task.FromResult(new DiscordChannel
            {
                Id = id,
                Identifier = id.ToString(),
                Name = id.ToString(),
                Client = this,
            });
        }

        public Task<DiscordGuild> GetGuildAsync(ulong id)
        {
            if (Guilds.TryGetValue(id, out DiscordGuild? found))
                return Task.FromResult(found);

            return Task.FromResult(new DiscordGuild { Id = id, Identifier = id.ToString(), Name = id.ToString() });
        }

        public Task<DiscordProfile> GetUserProfileAsync(ulong userId, bool updateCache = false)
        {
            DiscordUser user = _users.Values.FirstOrDefault(candidate => candidate.Id == userId) ?? new DiscordUser { Id = userId };
            return Task.FromResult(new DiscordProfile { User = user });
        }

        public async Task<IReadOnlyList<DiscordMessage>> GetMessagesAsync(DiscordChannel conversation, int count = 50)
        {
            if (conversation is null || string.IsNullOrEmpty(conversation.Identifier))
                return Array.Empty<DiscordMessage>();

            List<ConversationItem> items = await _core
                .FetchMessages(FindConversation(conversation.Identifier), Fetch.Newest, count)
                .ConfigureAwait(false);

            return items.OfType<Message>().Select(message => FromYggdrasil(message, conversation)).ToArray();
        }

        public async Task<DiscordMessage> SendMessageAsync(DiscordChannel conversation, DiscordMessageBuilder builder)
        {
            if (conversation is null || string.IsNullOrEmpty(conversation.Identifier))
                return new DiscordMessage { Channel = conversation ?? new DiscordChannel() };

            Attachment? attachment = null;
            if (builder.Files.Count > 0)
            {
                (string name, byte[] data) = builder.Files[0];
                attachment = new Attachment(data, name);
            }

            string? parentId = builder.ReplyId.HasValue ? builder.ReplyId.Value.ToString() : null;
            await _core.SendMessage(FindConversation(conversation.Identifier), builder.Content, attachment, parentId).ConfigureAwait(false);

            return new DiscordMessage(this)
            {
                Identifier = "",
                Content = builder.Content,
                Author = CurrentUser,
                Channel = conversation,
                ChannelId = conversation.Id,
                Guild = conversation.Guild,
                Timestamp = DateTimeOffset.Now,
                Attachments = builder.Files
                    .Select(file => new DiscordAttachment { FileName = file.Name, FileSize = file.Data.LongLength })
                    .ToArray(),
            };
        }

        public async Task EditMessageAsync(DiscordMessage message, string content)
        {
            if (message is null || string.IsNullOrEmpty(message.Identifier))
                return;

            Conversation conversation = FindConversation(message.Channel?.Identifier ?? message.Identifier);
            await _core.EditMessage(conversation, message.Identifier, content ?? "").ConfigureAwait(false);
            message.Content = content ?? "";
        }

        public async Task DeleteMessageAsync(DiscordChannel conversation, DiscordMessage message)
        {
            if (message is null || string.IsNullOrEmpty(message.Identifier))
                return;

            Conversation target = FindConversation(conversation?.Identifier ?? message.Channel?.Identifier ?? message.Identifier);
            await _core.DeleteMessage(target, message.Identifier).ConfigureAwait(false);
        }

        public Task TriggerTypingAsync(DiscordChannel conversation)
        {
            if (conversation is null || string.IsNullOrEmpty(conversation.Identifier))
                return Task.CompletedTask;

            return _core.SetTyping(conversation.Identifier, true);
        }

        public DiscordMessage FromYggdrasil(Message message, DiscordChannel? conversation = null)
        {
            DiscordChannel channel = conversation
                ?? FindProtocolConversation(message.ConversationId)
                ?? new DiscordChannel { Identifier = message.ConversationId ?? "", Client = this };

            DiscordUser author = _users.TryGetValue(message.Author?.Identifier ?? "", out DiscordUser? knownAuthor)
                ? knownAuthor
                : DiscordUser.FromYggdrasil(message.Author);

            DiscordMessage result = new DiscordMessage(this)
            {
                Id = ProtocolId.FromString(message.Identifier),
                Identifier = message.Identifier ?? "",
                Content = message.Text ?? "",
                Author = author,
                Channel = channel,
                ChannelId = channel.Id,
                Guild = channel.Guild,
                Timestamp = message.Time,
                Attachments = (message.Attachments ?? Array.Empty<Attachment>())
                    .Select(DiscordAttachment.FromYggdrasil)
                    .ToArray(),
                Embeds = Array.Empty<DiscordEmbed>(),
            };

            List<DiscordUser> mentions = new List<DiscordUser>();
            foreach (string identifier in ExtractMentionIdentifiers(result.Content))
            {
                if (_users.TryGetValue(identifier, out DiscordUser? mentioned))
                    mentions.Add(mentioned);
            }
            result.MentionedUsers = mentions;

            return result;
        }

        private async Task LoadCachesAsync()
        {
            User me = await _core.GetUserInfo().ConfigureAwait(false);
            CurrentUser = DiscordUser.FromYggdrasil(me);
            _users[me.Identifier ?? ""] = CurrentUser;

            List<Server> servers = await _core.FetchServers().ConfigureAwait(false);
            Guilds.Clear();
            _serversByIdentifier.Clear();
            foreach (Server server in servers ?? new List<Server>())
            {
                DiscordGuild converted = DiscordGuild.FromYggdrasil(server, CurrentUser, this);
                Guilds[converted.Id] = converted;
                _serversByIdentifier[converted.Identifier] = converted;
            }

            List<DirectMessage> contacts = await _core.FetchContacts().ConfigureAwait(false);
            foreach (DirectMessage contact in contacts ?? new List<DirectMessage>())
            {
                if (contact.Partner is not null)
                    _users[contact.Partner.Identifier ?? ""] = DiscordUser.FromYggdrasil(contact.Partner);
            }

            List<Conversation> conversations = await _core.FetchConversations().ConfigureAwait(false);
            Conversations.Clear();
            PrivateChannels.Clear();
            _conversationsByIdentifier.Clear();

            foreach (Conversation conversation in conversations ?? new List<Conversation>())
            {
                DiscordGuild? server = null;
                if (conversation is ServerChannel channel && !string.IsNullOrEmpty(channel.ParentServerID))
                    _serversByIdentifier.TryGetValue(channel.ParentServerID, out server);

                DiscordChannel converted = conversation switch
                {
                    DirectMessage dm => DiscordChannel.FromDirectMessage(dm, this),
                    Group group => DiscordChannel.FromGroup(group, this),
                    _ => DiscordChannel.FromYggdrasil(conversation, server, this),
                };

                Conversations[converted.Id] = converted;
                _conversationsByIdentifier[converted.Identifier] = converted;
                if (converted.Type is ChannelType.Private or ChannelType.Group)
                    PrivateChannels[converted.Id] = converted;
            }

            foreach (DiscordGuild server in Guilds.Values)
            {
                foreach (KeyValuePair<ulong, DiscordChannel> pair in server.Channels)
                {
                    Conversations[pair.Key] = pair.Value;
                    _conversationsByIdentifier[pair.Value.Identifier] = pair.Value;
                }
            }
        }

        private Conversation FindConversation(string identifier)
        {
            if (_conversationsByIdentifier.TryGetValue(identifier ?? "", out DiscordChannel? found))
                return new StubConversation(found.Identifier);

            return new StubConversation(identifier ?? "");
        }

        private DiscordChannel? FindProtocolConversation(string identifier)
        {
            _conversationsByIdentifier.TryGetValue(identifier ?? "", out DiscordChannel? found);
            return found;
        }

        private static IEnumerable<string> ExtractMentionIdentifiers(string text)
        {
            if (string.IsNullOrEmpty(text))
                yield break;

            for (int i = 0; i < text.Length; i++)
            {
                if (text[i] != '@' && text[i] != '<')
                    continue;

                int start = i + 1;
                if (text[i] == '<' && start < text.Length && text[start] == '@')
                    start++;

                int end = start;
                while (end < text.Length && char.IsDigit(text[end]))
                    end++;

                if (end > start)
                    yield return text.Substring(start, end - start);

                i = end - 1;
            }
        }

        private async Task<string?> HandleCaptcha(CaptchaRequest request)
        {
            CaptchaRequestEventArgs args = new CaptchaRequestEventArgs
            {
                Request = new DiscordCaptchaRequest
                {
                    SiteKey = request.SiteKey ?? "",
                    Service = request.Service ?? "",
                    RequestData = request.RqData ?? "",
                    RequestToken = request.RqToken ?? "",
                    Key = Array.Empty<string>(),
                },
            };

            if (CaptchaRequested is not null)
                await CaptchaRequested(this, args).ConfigureAwait(false);

            return args.Response.Solution;
        }

        private void OnMessageTube(object? sender, MessageBottle bottle)
        {
            switch (bottle)
            {
                case MessageRecievedBottle received when received.Item is Message message:
                    _ = InvokeAsync(MessageCreated, new MessageCreateEventArgs { Message = FromYggdrasil(message) });
                    break;
                case MessageEditedBottle edited when edited.NewItem is Message message:
                    _ = InvokeAsync(MessageUpdated, new MessageUpdateEventArgs { Message = FromYggdrasil(message) });
                    break;
                case MessageDeletedBottle deleted:
                    _ = InvokeAsync(
                        MessageDeleted,
                        new MessageDeleteEventArgs
                        {
                            Message = new DiscordMessage
                            {
                                Identifier = deleted.DeletedItemId ?? "",
                                Id = ProtocolId.FromString(deleted.DeletedItemId),
                                Channel = FindProtocolConversation(bottle.ConversationId) ?? new DiscordChannel { Identifier = bottle.ConversationId ?? "", Client = this },
                            },
                        });
                    break;
            }
        }

        private void OnListTube(object? sender, ListBottle bottle)
        {
            if (bottle is not ListItemUpdatedBottle updated)
                return;

            if (updated.Item is User user)
            {
                DiscordUser protocolUser = _users.TryGetValue(user.Identifier ?? "", out DiscordUser? known)
                    ? known
                    : DiscordUser.FromYggdrasil(user);
                _users[user.Identifier ?? ""] = protocolUser;
                _ = InvokeAsync(
                    PresenceUpdated,
                    new PresenceUpdateEventArgs
                    {
                        User = protocolUser,
                        PresenceAfter = protocolUser.Presence,
                    });
            }
            else if (updated.Item is Conversation conversation)
            {
                _ = InvokeAsync(
                    ChannelUpdated,
                    new ChannelUpdateEventArgs { Channel = FindProtocolConversation(conversation.Identifier) ?? DiscordChannel.FromYggdrasil(conversation, null, this) });
            }
            else if (updated.Item is Server server)
            {
                DiscordGuild converted = DiscordGuild.FromYggdrasil(server, CurrentUser, this);
                Guilds[converted.Id] = converted;
                _serversByIdentifier[converted.Identifier] = converted;
            }
        }

        private void OnTypingUsersChanged(object? sender, NotifyCollectionChangedEventArgs args)
        {
            if (args.NewItems is null)
                return;

            foreach (object item in args.NewItems)
            {
                if (item is not User user)
                    continue;

                DiscordUser protocolUser = _users.TryGetValue(user.Identifier ?? "", out DiscordUser? known)
                    ? known
                    : DiscordUser.FromYggdrasil(user);
                _users[user.Identifier ?? ""] = protocolUser;
                _ = InvokeAsync(TypingStarted, new TypingStartEventArgs { User = protocolUser });
            }
        }

        private async Task InvokeAsync<TArgs>(AsyncEventHandler<DiscordClient, TArgs>? handler, TArgs args)
            where TArgs : DiscordEventArgs
        {
            if (handler is null)
                return;

            try
            {
                await handler.Invoke(this, args).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex);
            }
        }

        public async Task<global::Yggdrasil.Models.ActiveCall?> StartCallAsync(DiscordChannel channel, bool isVideoCall = false, bool startMuted = false)
        {
            if (_call is null || channel is null || string.IsNullOrEmpty(channel.Identifier))
                return null;

            return await _call.StartCall(FindConversation(channel.Identifier), isVideoCall, startMuted).ConfigureAwait(false);
        }

        public async Task EndCallAsync(global::Yggdrasil.Models.ActiveCall call)
        {
            if (_call is null || call is null)
                return;

            await _call.EndCall(call).ConfigureAwait(false);
        }

        public void Dispose()
        {
            if (_disposed)
                return;

            _disposed = true;
            _core.MessageTube -= OnMessageTube;
            _core.ListTube -= OnListTube;
            _core.TypingUsersList.CollectionChanged -= OnTypingUsersChanged;
            _core.Dispose();
        }

        private sealed class StubConversation : Conversation
        {
            public StubConversation(string identifier)
                : base("", identifier ?? "", 0) { }
        }
    }
}
