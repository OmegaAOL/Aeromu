﻿using Aeromu.Hoarder;
using Aeromu.ViewModels;
using Aeromu.Windows;
using Aeromu.Yggdrasil;
using Aeromu.Yggdrasil;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;

namespace Aeromu.Voice
{
    public class VoiceManager : ViewModelBase
    {
        public static VoiceManager Instance = new();
        private VoiceSocket? voiceSocket;
        public DiscordChannel? Channel => voiceSocket?.Channel;

        private ChannelViewModel? _channelVM;
        public ChannelViewModel? ChannelVM
        {
            get => _channelVM;
            set => SetProperty(ref _channelVM, value);
        }

        public async Task LeaveVoiceChannel()
        {
            if (voiceSocket is null)
                return;
            await voiceSocket.DisconnectAndDispose();
            voiceSocket = null;
            ChannelVM = null;
        }

        public async Task JoinVoiceChannel(DiscordChannel channel)
        {
            await LeaveVoiceChannel();
            voiceSocket = new(Discord.Client);
            await voiceSocket.ConnectAsync(channel);
            voiceSocket.Recorder.SetInputDevice(Settings.SettingsManager.Instance.InputDeviceIndex);
            ChannelVM = ChannelViewModel.FromChannel(channel);
        }
    }
}
