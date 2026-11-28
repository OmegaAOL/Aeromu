﻿﻿using Aeromu.Yggdrasil;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Aeromu.ViewModels
{
    public class DebugWindowViewModel : ViewModelBase
    {
        private UserStatus _userStatus = UserStatus.Online;
        public UserStatus UserStatus
        {
            get => _userStatus;
            set => SetProperty(ref _userStatus, value);
        }
    }
}
