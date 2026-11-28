using Aeromu.Theme;
using global::Yggdrasil.Enumerations;
using global::Yggdrasil.Models;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Aeromu.ViewModels
{
    public sealed class LoginPluginOption
    {
        public string InternalName { get; set; } = "";
        public string Name { get; set; } = "";
        public global::Yggdrasil.ICore Core { get; set; } = null!;
        public override string ToString() => Name;
    }

    public sealed class LoginMethodOption
    {
        public AuthenticationMethod Method { get; set; }
        public string Label { get; set; } = "";
        public string UsernameLabel { get; set; } = "";
        public string PasswordLabel { get; set; } = "";
        public string CustomAuthLabel { get; set; } = "";
        public string Url { get; set; } = "";
        public override string ToString() => Label;
    }

    public class LoginWindowViewModel : ViewModelBase
    {
        private SceneViewModel _scene;
        public SceneViewModel Scene
        {
            get => _scene;
            set => SetProperty(ref _scene, value);
        }

        private bool _notLoggingIn = true;
        public bool NotLoggingIn
        {
            get => _notLoggingIn;
            set => SetProperty(ref _notLoggingIn, value);
        }

        private bool _editBoxHasContent = false;
        public bool EditBoxHasContent
        {
            get => _editBoxHasContent;
            set => SetProperty(ref _editBoxHasContent, value);
        }

        private bool _mfaRequired = false;
        public bool MFARequired
        {
            get => _mfaRequired;
            set => SetProperty(ref _mfaRequired, value);
        }

        private string _loginStatus = "Available";
        public string LoginStatus
        {
            get => _loginStatus;
            set => SetProperty(ref _loginStatus, value);
        }

        private ObservableCollection<LoginPluginOption> _plugins = new();
        public ObservableCollection<LoginPluginOption> Plugins
        {
            get => _plugins;
            set => SetProperty(ref _plugins, value);
        }

        private LoginPluginOption? _selectedPlugin;
        public LoginPluginOption? SelectedPlugin
        {
            get => _selectedPlugin;
            set => SetProperty(ref _selectedPlugin, value);
        }

        private ObservableCollection<LoginMethodOption> _authenticationMethods = new();
        public ObservableCollection<LoginMethodOption> AuthenticationMethods
        {
            get => _authenticationMethods;
            set => SetProperty(ref _authenticationMethods, value);
        }

        private LoginMethodOption? _selectedAuthenticationMethod;
        public LoginMethodOption? SelectedAuthenticationMethod
        {
            get => _selectedAuthenticationMethod;
            set => SetProperty(ref _selectedAuthenticationMethod, value);
        }

        private string _usernameLabel = "Username";
        public string UsernameLabel
        {
            get => _usernameLabel;
            set => SetProperty(ref _usernameLabel, value);
        }

        private string _passwordLabel = "Password";
        public string PasswordLabel
        {
            get => _passwordLabel;
            set => SetProperty(ref _passwordLabel, value);
        }

        private bool _hasSecondCredential = true;
        public bool HasSecondCredential
        {
            get => _hasSecondCredential;
            set => SetProperty(ref _hasSecondCredential, value);
        }

        private bool _isQrCode = false;
        public bool IsQrCode
        {
            get => _isQrCode;
            set => SetProperty(ref _isQrCode, value);
        }

        private string _qrCode = "";
        public string QrCode
        {
            get => _qrCode;
            set => SetProperty(ref _qrCode, value);
        }
    }
}
