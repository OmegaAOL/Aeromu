using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using Yggdrasil.Models;

namespace Aeromu.Yggdrasil
{
    public enum TokenType { User, Bot, Bearer }

    public abstract class BaseDiscordClient { }

    public sealed class SavedLoginCredential
    {
        public string Plugin { get; set; } = "";
        public global::Yggdrasil.Enumerations.AuthenticationMethod Method { get; set; } = global::Yggdrasil.Enumerations.AuthenticationMethod.Token;
        public string Username { get; set; } = "";
        public string PasswordOrToken { get; set; } = "";
        public bool AutoLogin { get; set; } = true;
    }

    public enum UserStatus
    {
        Offline = 0,
        Online = 1,
        Idle = 2,
        DoNotDisturb = 4,
        Invisible = 5,
    }

    public static class UserStatusExtensions
    {
        public static string ToDiscordString(this UserStatus status) => status.ToProtocolString();

        public static UserStatus ToUserStatus(this string value) => value.ToProtocolPresenceStatus();

        public static string ToProtocolString(this UserStatus status)
        {
            return status switch
            {
                UserStatus.Online => "online",
                UserStatus.Idle => "idle",
                UserStatus.DoNotDisturb => "dnd",
                UserStatus.Invisible => "invisible",
                _ => "offline",
            };
        }

        public static UserStatus ToProtocolPresenceStatus(this string value)
        {
            return value?.ToLowerInvariant() switch
            {
                "online" => UserStatus.Online,
                "idle" => UserStatus.Idle,
                "dnd" => UserStatus.DoNotDisturb,
                "invisible" => UserStatus.Invisible,
                _ => UserStatus.Offline,
            };
        }

        public static global::Yggdrasil.Enumerations.PresenceStatus ToYggdrasil(this UserStatus status)
        {
            return status switch
            {
                UserStatus.Online => global::Yggdrasil.Enumerations.PresenceStatus.Online,
                UserStatus.Idle => global::Yggdrasil.Enumerations.PresenceStatus.Away,
                UserStatus.DoNotDisturb => global::Yggdrasil.Enumerations.PresenceStatus.DoNotDisturb,
                UserStatus.Invisible => global::Yggdrasil.Enumerations.PresenceStatus.Invisible,
                _ => global::Yggdrasil.Enumerations.PresenceStatus.Offline,
            };
        }

        public static UserStatus FromYggdrasil(this global::Yggdrasil.Enumerations.PresenceStatus status)
        {
            return status switch
            {
                global::Yggdrasil.Enumerations.PresenceStatus.Online => UserStatus.Online,
                global::Yggdrasil.Enumerations.PresenceStatus.OnlineMobile => UserStatus.Online,
                global::Yggdrasil.Enumerations.PresenceStatus.Away => UserStatus.Idle,
                global::Yggdrasil.Enumerations.PresenceStatus.AwayMobile => UserStatus.Idle,
                global::Yggdrasil.Enumerations.PresenceStatus.DoNotDisturb => UserStatus.DoNotDisturb,
                global::Yggdrasil.Enumerations.PresenceStatus.DoNotDisturbMobile => UserStatus.DoNotDisturb,
                global::Yggdrasil.Enumerations.PresenceStatus.Invisible => UserStatus.Invisible,
                _ => UserStatus.Offline,
            };
        }
    }

    public enum ChannelType
    {
        Text,
        Private,
        Group,
        Category,
        Voice,
        Announcement,
        Stage,
        Forum,
        News,
        Unknown,
    }

    public enum MessageType
    {
        Default,
        Reply,
        GuildMemberJoin,
        UserPremiumGuildSubscription,
        TierOneUserPremiumGuildSubscription,
        TierTwoUserPremiumGuildSubscription,
        TierThreeUserPremiumGuildSubscription,
        RecipientAdd,
        RecipientRemove,
        Call,
        ChannelFollowAdd,
        GuildDiscoveryDisqualified,
        GuildDiscoveryRequalified,
        GuildDiscoveryGracePeriodInitialWarning,
        GuildDiscoveryGracePeriodFinalWarning,
        ChannelPinnedMessage,
        ChannelNameChange,
    }

    [Flags]
    public enum Permissions
    {
        AccessChannels = 1 << 0,
        SendMessages = 1 << 1,
        ManageMessages = 1 << 2,
        AddReactions = 1 << 3,
        AttachFiles = 1 << 4,
    }

    public static class PermissionsExtensions
    {
        public static bool HasPermission(this Permissions permissions, Permissions permission)
            => (permissions & permission) == permission;
    }

    public enum ActivityType { Custom, Playing, Streaming, ListeningTo, Watching, Competing }

    public enum DiscordRelationshipType { Friend, Blocked, Pending, Unknown }

    [Flags]
    public enum DiscordIntents { None = 0, All = 1 }

    public static class ProtocolId
    {
        public static ulong FromString(string? value)
        {
            if (string.IsNullOrEmpty(value))
                return 0;

            if (ulong.TryParse(value, out ulong parsed))
                return parsed;

            unchecked
            {
                ulong hash = 14695981039346656037UL;
                foreach (char c in value)
                {
                    hash ^= c;
                    hash *= 1099511628211UL;
                }
                return hash == 0 ? 1 : hash;
            }
        }
    }

    public readonly struct DiscordColor
    {
        public int Value { get; }
        public byte R => (byte)((Value >> 16) & 0xFF);
        public byte G => (byte)((Value >> 8) & 0xFF);
        public byte B => (byte)(Value & 0xFF);

        public DiscordColor(int value) => Value = value;

        public DiscordColor(uint value) : this((int)value) { }

        public override string ToString() => $"#{Value:X6}";
    }

    public sealed class DiscordEmbedField
    {
        public string Name { get; set; } = "";
        public string Value { get; set; } = "";
        public bool Inline { get; set; }
    }

    public sealed class DiscordEmbedAuthor
    {
        public string Name { get; set; } = "";
        public Uri? Url { get; set; }
        public Uri? IconUrl { get; set; }
    }

    public sealed class DiscordEmbedProvider
    {
        public string Name { get; set; } = "";
        public Uri? Url { get; set; }
    }

    public sealed class DiscordEmbedImage
    {
        public int Width { get; set; }
        public int Height { get; set; }
        public string? Url { get; set; }
        public string? ProxyUrl { get; set; }
    }

    public sealed class DiscordEmbedThumbnail
    {
        public int Width { get; set; }
        public int Height { get; set; }
        public string? Url { get; set; }
        public string? ProxyUrl { get; set; }
    }

    public sealed class DiscordEmbedFooter
    {
        public string Text { get; set; } = "";
    }

    public sealed class DiscordEmbedVideo
    {
        public string? Url { get; set; }
    }

    public sealed class DiscordEmbed
    {
        public IReadOnlyList<DiscordEmbedField> Fields { get; set; } = Array.Empty<DiscordEmbedField>();
        public DiscordEmbedAuthor? Author { get; set; }
        public DiscordColor Color { get; set; } = new DiscordColor(0);
        public string Description { get; set; } = "";
        public DiscordEmbedFooter? Footer { get; set; }
        public DiscordEmbedImage? Image { get; set; }
        public DiscordEmbedThumbnail? Thumbnail { get; set; }
        public DiscordEmbedProvider? Provider { get; set; }
        public DateTimeOffset? Timestamp { get; set; }
        public string Title { get; set; } = "";
        public string Type { get; set; } = "Rich";
        public Uri? Url { get; set; }
        public DiscordEmbedVideo? Video { get; set; }
    }

    public sealed class DiscordAttachment
    {
        public ulong Id { get; set; }
        public string FileName { get; set; } = "";
        public string? Url { get; set; }
        public string? ProxyUrl { get; set; }
        public int? Width { get; set; }
        public int? Height { get; set; }
        public long FileSize { get; set; }

        public static DiscordAttachment FromYggdrasil(Attachment attachment)
        {
            if (attachment is null)
                return new DiscordAttachment();

            return new DiscordAttachment
            {
                Id = ProtocolId.FromString(attachment.Url ?? attachment.Name),
                FileName = attachment.Name ?? "attachment",
                Url = attachment.Url,
                ProxyUrl = attachment.Url,
                FileSize = attachment.File?.LongLength ?? 0,
            };
        }
    }

    public sealed class DiscordRole
    {
        public ulong Id { get; set; }
        public string Name { get; set; } = "";
        public int Position { get; set; }
        public string? IconUrl { get; set; }
        public DiscordColor Color { get; set; } = new DiscordColor(0);

        public static DiscordRole FromYggdrasil(Role role)
        {
            return new DiscordRole
            {
                Id = ProtocolId.FromString(role.Identifier),
                Name = role.DisplayName ?? "",
                Position = 0,
                IconUrl = null,
                Color = new DiscordColor(role.HexColor),
            };
        }
    }

    public sealed class DiscordCustomStatus
    {
        public string Name { get; set; } = "";
    }

    public sealed class DiscordRichPresence
    {
        public string State { get; set; } = "";
        public string Details { get; set; } = "";
    }

    public sealed class DiscordActivity
    {
        public string Name { get; set; } = "";
        public ActivityType ActivityType { get; set; }
        public DiscordCustomStatus? CustomStatus { get; set; }
        public DiscordRichPresence? RichPresence { get; set; }
    }

    public sealed class DiscordPresence
    {
        public UserStatus Status { get; set; }
        public IReadOnlyList<DiscordActivity> Activities { get; set; } = Array.Empty<DiscordActivity>();
        public DiscordUser? User { get; set; }

        public static DiscordPresence FromUser(User user)
        {
            DiscordActivity? activity = string.IsNullOrEmpty(user.Status)
                ? null
                : new DiscordActivity
                {
                    Name = user.Status,
                    ActivityType = ActivityType.Custom,
                    CustomStatus = new DiscordCustomStatus { Name = user.Status },
                    RichPresence = new DiscordRichPresence { Details = user.Status },
                };

            return new DiscordPresence
            {
                Status = user.ConnectionStatus.FromYggdrasil(),
                Activities = activity is null ? Array.Empty<DiscordActivity>() : new[] { activity },
            };
        }
    }

    public sealed class DiscordUser
    {
        public ulong Id { get; set; }
        public string Identifier { get; set; } = "";
        public string Username { get; set; } = "";
        public string DisplayName { get; set; } = "";
        public string AvatarUrl { get; set; } = "";
        public byte[]? Avatar { get; set; }
        public DiscordPresence? Presence { get; set; }
        public DiscordColor? BannerColor { get; set; }

        internal static string ToAvatarUrl(byte[]? avatar)
            => avatar is { Length: > 0 } ? "data:image/png;base64," + Convert.ToBase64String(avatar) : "";

        public static DiscordUser FromYggdrasil(User user)
        {
            if (user is null)
                return new DiscordUser();

            return new DiscordUser
            {
                Id = ProtocolId.FromString(user.Identifier),
                Identifier = user.Identifier ?? "",
                Username = user.Username ?? "",
                DisplayName = user.DisplayName ?? user.Username ?? "",
                Avatar = user.Avatar,
                AvatarUrl = ToAvatarUrl(user.Avatar),
                Presence = DiscordPresence.FromUser(user),
            };
        }
    }

    public sealed class DiscordMember
    {
        public ulong Id { get; set; }
        public string Identifier { get; set; } = "";
        public string Username { get; set; } = "";
        public string DisplayName { get; set; } = "";
        public string Nickname { get; set; } = "";
        public string AvatarUrl { get; set; } = "";
        public byte[]? Avatar { get; set; }
        public DiscordPresence? Presence { get; set; }
        public IReadOnlyList<DiscordRole> Roles { get; set; } = Array.Empty<DiscordRole>();
        public DiscordColor Color { get; set; } = new DiscordColor(0);

        public static DiscordMember FromYggdrasil(ServerMember member)
        {
            if (member?.User is null)
                return new DiscordMember();

            DiscordColor color = new DiscordColor(0);
            Role? topRole = member.Roles?.FirstOrDefault();
            if (topRole is not null)
                color = new DiscordColor(topRole.HexColor);

            return new DiscordMember
            {
                Id = ProtocolId.FromString(member.User.Identifier),
                Identifier = member.User.Identifier ?? "",
                Username = member.User.Username ?? "",
                DisplayName = string.IsNullOrEmpty(member.Nickname) ? member.User.DisplayName ?? member.User.Username ?? "" : member.Nickname,
                Nickname = member.Nickname ?? "",
                Avatar = member.User.Avatar,
                AvatarUrl = DiscordUser.ToAvatarUrl(member.User.Avatar),
                Presence = DiscordPresence.FromUser(member.User),
                Roles = member.Roles?.Select(DiscordRole.FromYggdrasil).ToArray() ?? Array.Empty<DiscordRole>(),
                Color = color,
            };
        }
    }

    public sealed class DiscordEmoji
    {
        public ulong Id { get; set; }
        public string Name { get; set; } = "";
        public string SearchName { get; set; } = "";
        public string Url { get; set; } = "";

        public static DiscordEmoji FromName(DiscordClient client, string text)
        {
            string name = text?.Trim(':') ?? "";
            return new DiscordEmoji
            {
                Id = ProtocolId.FromString(name),
                Name = name,
                SearchName = name.Replace(" ", "_"),
            };
        }

        public static bool TryFromUnicode(char value, out DiscordEmoji emoji)
        {
            emoji = new DiscordEmoji
            {
                Id = value,
                Name = value.ToString(),
                SearchName = value.ToString(),
            };
            return true;
        }

        public static bool TryFromUnicode(string value, out DiscordEmoji emoji)
        {
            emoji = new DiscordEmoji
            {
                Id = ProtocolId.FromString(value),
                Name = value ?? "",
                SearchName = value ?? "",
            };
            return true;
        }

        public override string ToString() => Name;
    }

    public sealed class DiscordVoiceState
    {
        public DiscordUser User { get; set; } = new DiscordUser();
        public DiscordChannel? Channel { get; set; }
    }

    public sealed class DiscordProfile
    {
        public DiscordUser User { get; set; } = new DiscordUser();
        public DiscordColor? BannerColor { get; set; }
    }

    public sealed class DiscordRelationship
    {
        public ulong UserId { get; set; }
        public DiscordRelationshipType RelationshipType { get; set; }
    }

    public sealed class DiscordMessage
    {
        private readonly DiscordClient? _client;

        public ulong Id { get; set; }
        public string Identifier { get; set; } = "";
        public string Content { get; set; } = "";
        public DiscordUser Author { get; set; } = new DiscordUser();
        public DiscordChannel Channel { get; set; } = new DiscordChannel();
        public ulong ChannelId { get; set; }
        public DiscordGuild? Guild { get; set; }
        public DateTimeOffset Timestamp { get; set; }
        public IReadOnlyList<DiscordUser> MentionedUsers { get; set; } = Array.Empty<DiscordUser>();
        public IReadOnlyList<DiscordRole> MentionedRoles { get; set; } = Array.Empty<DiscordRole>();
        public IReadOnlyList<DiscordChannel> MentionedChannels { get; set; } = Array.Empty<DiscordChannel>();
        public bool MentionEveryone { get; set; }
        public IReadOnlyList<DiscordEmbed> Embeds { get; set; } = Array.Empty<DiscordEmbed>();
        public IReadOnlyList<DiscordAttachment> Attachments { get; set; } = Array.Empty<DiscordAttachment>();
        public MessageType? MessageType { get; set; }
        public bool IsTTS { get; set; }
        public DiscordMessage? ReferencedMessage { get; set; }
        public DiscordMessage? ParentMessage => ReferencedMessage;
        public Uri JumpLink { get; set; } = new Uri("about:blank");

        public DiscordMessage() { }

        internal DiscordMessage(DiscordClient client) => _client = client;

        public async Task ModifyAsync(string content)
        {
            if (_client is not null)
                await _client.EditMessageAsync(this, content).ConfigureAwait(false);
        }
    }

    public sealed class DiscordMessageBuilder
    {
        public string Content { get; private set; } = "";
        public ulong? ReplyId { get; private set; }
        public bool MentionReply { get; private set; }
        public List<(string Name, byte[] Data)> Files { get; } = new();

        public DiscordMessageBuilder WithContent(string content)
        {
            Content = content ?? "";
            return this;
        }

        public DiscordMessageBuilder WithReply(ulong? messageId, bool mention = false)
        {
            ReplyId = messageId;
            MentionReply = mention;
            return this;
        }

        public DiscordMessageBuilder AddFile(string name, byte[] data)
        {
            Files.Add((name, data ?? Array.Empty<byte>()));
            return this;
        }

        public DiscordMessageBuilder AddFile(string name, System.IO.Stream stream)
        {
            using System.IO.MemoryStream memory = new System.IO.MemoryStream();
            stream?.CopyTo(memory);
            return AddFile(name, memory.ToArray());
        }
    }

    public sealed class DiscordConfiguration
    {
        public string Token { get; set; } = "";
        public TokenType TokenType { get; set; } = TokenType.Bot;
        public string PluginInternalName { get; set; } = "";
        public global::Yggdrasil.Enumerations.AuthenticationMethod AuthenticationMethod { get; set; } = global::Yggdrasil.Enumerations.AuthenticationMethod.Token;
        public string Username { get; set; } = "";
        public string Password { get; set; } = "";
        public bool AutoReconnect { get; set; } = true;
        public DiscordIntents Intents { get; set; } = DiscordIntents.All;
    }

    public sealed class DiscordCaptchaRequest
    {
        public string[] Key { get; set; } = Array.Empty<string>();
        public string SiteKey { get; set; } = "";
        public string Service { get; set; } = "";
        public string RequestData { get; set; } = "";
        public string RequestToken { get; set; } = "";
    }

    public readonly record struct DiscordCaptchaResponse(string Solution);

    public abstract class DiscordEventArgs : EventArgs { }

    public sealed class ReadyEventArgs : DiscordEventArgs { }

    public sealed class MessageCreateEventArgs : DiscordEventArgs
    {
        public DiscordMessage Message { get; set; } = new DiscordMessage();
        public DiscordChannel Channel => Message.Channel;
        public DiscordGuild? Guild => Message.Guild;
        public DiscordUser Author => Message.Author;
        public IReadOnlyList<DiscordUser> MentionedUsers => Message.MentionedUsers;
        public IReadOnlyList<DiscordRole> MentionedRoles => Message.MentionedRoles;
        public bool MentionEveryone => Message.MentionEveryone;
    }

    public sealed class MessageDeleteEventArgs : DiscordEventArgs
    {
        public DiscordMessage Message { get; set; } = new DiscordMessage();
        public DiscordChannel Channel => Message.Channel;
        public DiscordGuild? Guild => Message.Guild;
    }

    public sealed class MessageUpdateEventArgs : DiscordEventArgs
    {
        public DiscordMessage Message { get; set; } = new DiscordMessage();
        public DiscordChannel Channel => Message.Channel;
        public DiscordGuild? Guild => Message.Guild;
    }

    public sealed class TypingStartEventArgs : DiscordEventArgs
    {
        public DiscordUser User { get; set; } = new DiscordUser();
        public DiscordChannel Channel { get; set; } = new DiscordChannel();
        public DiscordGuild? Guild => Channel.Guild;
    }

    public sealed class ChannelCreateEventArgs : DiscordEventArgs
    {
        public DiscordChannel Channel { get; set; } = new DiscordChannel();
        public DiscordGuild? Guild => Channel.Guild;
    }

    public sealed class ChannelDeleteEventArgs : DiscordEventArgs
    {
        public DiscordChannel Channel { get; set; } = new DiscordChannel();
        public DiscordGuild? Guild => Channel.Guild;
    }

    public sealed class ChannelUpdateEventArgs : DiscordEventArgs
    {
        public DiscordChannel Channel { get; set; } = new DiscordChannel();
        public DiscordChannel ChannelAfter => Channel;
        public DiscordGuild? Guild => Channel.Guild;
    }

    public sealed class PresenceUpdateEventArgs : DiscordEventArgs
    {
        public DiscordUser User { get; set; } = new DiscordUser();
        public DiscordPresence? PresenceBefore { get; set; }
        public DiscordPresence? PresenceAfter { get; set; }
    }

    public sealed class VoiceStateUpdateEventArgs : DiscordEventArgs
    {
        public DiscordGuild? Guild { get; set; }
        public DiscordChannel? Channel { get; set; }
        public DiscordUser User { get; set; } = new DiscordUser();
        public DiscordVoiceState After { get; set; } = new DiscordVoiceState();
    }

    public sealed class CaptchaRequestEventArgs : DiscordEventArgs
    {
        public DiscordCaptchaRequest Request { get; set; } = new DiscordCaptchaRequest();
        internal DiscordCaptchaResponse Response { get; set; }
        public void SetResponse(DiscordCaptchaResponse response) => Response = response;
    }

    public sealed class UserSettingsProtoUpdateEventArgs : DiscordEventArgs
    {
        public string Base64EncodedProto { get; set; } = "";
    }

    public delegate Task AsyncEventHandler<in TSender, in TArgs>(TSender sender, TArgs args)
        where TArgs : DiscordEventArgs;

    public sealed class DiscordWebResponse
    {
        public string Response { get; set; } = "";
    }

    public class UnauthorizedException : Exception
    {
        public UnauthorizedException(string? message = null) : base(message) { }

        public DiscordWebResponse WebResponse { get; set; } = new DiscordWebResponse();
    }

    public sealed class DiscordUnauthorizedException : UnauthorizedException
    {
        public DiscordUnauthorizedException(string? message = null) : base(message) { }
    }

    public class BadRequestException : Exception
    {
        public BadRequestException(string? message = null) : base(message) { }
    }

    public class ServerErrorException : Exception
    {
        public ServerErrorException(string? message = null) : base(message) { }
    }

    public class TwoFactorRequiredException : Exception
    {
        public TwoFactorRequiredException(string? message = null) : base(message) { }
    }

    public class NotFoundException : Exception
    {
        public NotFoundException(string? message = null) : base(message) { }
    }

    public class DiscordChannel
    {
        public ulong Id { get; set; }
        public string Identifier { get; set; } = "";
        public string Name { get; set; } = "";
        public string Topic { get; set; } = "";
        public ChannelType Type { get; set; } = ChannelType.Text;
        public ulong? GuildId { get; set; }
        public ulong? ParentId { get; set; }
        public int Position { get; set; }
        public ulong? LastMessageId { get; set; }
        public DateTime LastMessageTime { get; set; }
        public DiscordGuild? Guild { get; set; }
        public ObservableCollection<DiscordUser> Recipients { get; } = new ObservableCollection<DiscordUser>();
        public int UnreadCount { get; set; }
        internal DiscordClient? Client { get; set; }

        public Task<IReadOnlyList<DiscordMessage>> GetMessagesAsync(int count = 50)
            => Client?.GetMessagesAsync(this, count) ?? Task.FromResult<IReadOnlyList<DiscordMessage>>(Array.Empty<DiscordMessage>());

        public Task<DiscordMessage> SendMessageAsync(DiscordMessageBuilder builder)
            => Client?.SendMessageAsync(this, builder) ?? Task.FromResult(new DiscordMessage());

        public Task TriggerTypingAsync()
            => Client?.TriggerTypingAsync(this) ?? Task.CompletedTask;

        public Task DeleteMessageAsync(DiscordMessage message)
            => Client?.DeleteMessageAsync(this, message) ?? Task.CompletedTask;

        public bool CanSendMessages { get; set; } = true;

        public Permissions PermissionsFor(DiscordMember? member)
        {
            Permissions permissions = Permissions.AccessChannels
                | Permissions.ManageMessages
                | Permissions.AddReactions
                | Permissions.AttachFiles;
            return CanSendMessages ? permissions | Permissions.SendMessages : permissions;
        }

        public static DiscordChannel FromYggdrasil(Conversation conversation, DiscordGuild? server = null, DiscordClient? client = null)
        {
            if (conversation is null)
                return new DiscordChannel();

            ChannelType type = ChannelType.Text;
            bool canSendMessages = true;
            if (conversation is ServerChannel serverChannel)
            {
                (type, canSendMessages) = serverChannel.ChannelType switch
                {
                    global::Yggdrasil.Enumerations.ChannelType.Voice => (ChannelType.Voice, true),
                    global::Yggdrasil.Enumerations.ChannelType.Announcement => (ChannelType.Announcement, true),
                    global::Yggdrasil.Enumerations.ChannelType.Forum => (ChannelType.Forum, true),
                    global::Yggdrasil.Enumerations.ChannelType.ReadOnly => (ChannelType.Text, false),
                    global::Yggdrasil.Enumerations.ChannelType.Restricted => (ChannelType.Text, false),
                    global::Yggdrasil.Enumerations.ChannelType.NoAccess => (ChannelType.Unknown, false),
                    _ => (ChannelType.Text, true),
                };
            }

            DiscordChannel result = conversation is DirectMessage or Group
                ? new DiscordDmChannel()
                : new DiscordChannel();

            result.Id = ProtocolId.FromString(conversation.Identifier);
            result.Identifier = conversation.Identifier ?? "";
            result.Name = conversation.DisplayName ?? "";
            result.Topic = conversation.Description ?? "";
            result.Type = type;
            result.GuildId = server?.Id;
            result.Guild = server;
            result.Position = conversation is ServerChannel sc ? sc.Position : 0;
            result.ParentId = conversation is ServerChannel channel && !string.IsNullOrEmpty(channel.CategoryID)
                ? ProtocolId.FromString(channel.CategoryID)
                : null;
            result.LastMessageTime = conversation.LastMessageTime;
            result.UnreadCount = conversation.UnreadCount;
            result.CanSendMessages = canSendMessages;
            result.Client = client;

            return result;
        }

        public static DiscordChannel FromDirectMessage(DirectMessage dm, DiscordClient? client = null)
        {
            DiscordDmChannel result = (DiscordDmChannel)FromYggdrasil(dm, null, client);
            result.Type = ChannelType.Private;
            if (dm.Partner is not null)
                result.Recipients.Add(DiscordUser.FromYggdrasil(dm.Partner));
            return result;
        }

        public static DiscordChannel FromGroup(Group group, DiscordClient? client = null)
        {
            DiscordChannel result = FromYggdrasil(group, null, client);
            result.Type = ChannelType.Group;
            foreach (User member in group.Members ?? Array.Empty<User>())
                result.Recipients.Add(DiscordUser.FromYggdrasil(member));
            return result;
        }
    }

    public sealed class DiscordDmChannel : DiscordChannel
    {
    }

    public sealed class DiscordGuild
    {
        public ulong Id { get; set; }
        public string Identifier { get; set; } = "";
        public string Name { get; set; } = "";
        public DateTimeOffset JoinedAt { get; set; }
        public DiscordMember? CurrentMember { get; set; }
        public Dictionary<ulong, DiscordChannel> Channels { get; set; } = new();
        public Dictionary<ulong, DiscordMember> Members { get; set; } = new();
        public Dictionary<ulong, DiscordEmoji> Emojis { get; set; } = new();
        public Dictionary<ulong, DiscordVoiceState> VoiceStates { get; set; } = new();

        public Task<DiscordMember?> GetMemberAsync(ulong userId, bool updateCache = false)
        {
            Members.TryGetValue(userId, out DiscordMember? member);
            return Task.FromResult(member);
        }

        public static DiscordGuild FromYggdrasil(Server server, DiscordUser? currentUser = null, DiscordClient? client = null)
        {
            DiscordGuild result = new DiscordGuild
            {
                Id = ProtocolId.FromString(server.Identifier),
                Identifier = server.Identifier ?? "",
                Name = server.DisplayName ?? "",
            };

            foreach (Role role in server.Roles ?? new List<Role>())
            {
                DiscordRole converted = DiscordRole.FromYggdrasil(role);
                foreach (ServerMember member in server.Members ?? new List<ServerMember>())
                {
                    if (member.User?.Identifier == role.Identifier)
                        result.Members[ProtocolId.FromString(member.User.Identifier)]?.Roles.ToList().Add(converted);
                }
            }

            foreach (ServerMember member in server.Members ?? new List<ServerMember>())
            {
                DiscordMember converted = DiscordMember.FromYggdrasil(member);
                result.Members[converted.Id] = converted;
                if (currentUser is not null && converted.Identifier == currentUser.Identifier)
                    result.CurrentMember = converted;
            }

            foreach (ServerChannel channel in server.Channels ?? new List<ServerChannel>())
            {
                DiscordChannel converted = DiscordChannel.FromYggdrasil(channel, result, client);
                result.Channels[converted.Id] = converted;
            }

            return result;
        }
    }

    public sealed class VoiceRecorder
    {
        public void SetInputDevice(int index) { }
    }

    public sealed class VoiceSocket
    {
        private readonly DiscordClient _client;
        private global::Yggdrasil.Models.ActiveCall? _call;

        public DiscordChannel? Channel { get; private set; }
        public VoiceRecorder Recorder { get; } = new VoiceRecorder();

        public VoiceSocket(DiscordClient client) => _client = client;

        public async Task ConnectAsync(DiscordChannel channel)
        {
            Channel = channel;
            _call = await _client.StartCallAsync(channel).ConfigureAwait(false);
        }

        public async Task DisconnectAndDispose()
        {
            if (_call is not null)
                await _client.EndCallAsync(_call).ConfigureAwait(false);

            _call = null;
            Channel = null;
        }
    }

    public static class VoiceInputDevices
    {
        public static List<string> FetchInputDevices() => new List<string>();
    }

}
