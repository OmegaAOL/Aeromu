using Aeromu.Enums;
using Aeromu.Hoarder;
using Aeromu.Plugins;
using Aeromu.Settings;
using Aeromu.Theme;
using Aeromu.ViewModels;
using Aeromu.Yggdrasil;
using Aeromu.Yggdrasil;
using Microsoft.Web.WebView2.Core;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace Aeromu.Windows
{
    public partial class Login : Window
    {
        public const string HELP_LOGON_URI = "https://github.com/TheSkymuTeam/Aeromu/wiki/Get-help-logging-in";
        public const string HELP_GET_TOKEN_URI = HELP_LOGON_URI + "#token-logon";

        public LoginWindowViewModel ViewModel { get; set; } = new LoginWindowViewModel();
        public Login(bool alreadyErrored = false, AeromuLoginStatus previousError = AeromuLoginStatus.Success)
        {
            InitializeComponent();
            DataContext = ViewModel;
            ViewModel.Scene = ThemeService.Instance.Scenes.FirstOrDefault(x => x.Default);

            DataObject.AddPastingHandler(Password, OnPasteIntoTokenInputBox);
            LoadOptions();

            if (alreadyErrored)
            {
                Show();
                ShowErrorDialog(previousError);
            }
        }

        private void ShowErrorDialog(AeromuLoginStatus loginStatus)
        {
            List<Inline> message = loginStatus switch
            {
                AeromuLoginStatus.Success => new() {
                    new Run("Invalid data passed to constructor. This is an error meant to be seen by Aeromu developers.") },

                AeromuLoginStatus.Unauthorized => new() {
                    new Run("The credentials you entered were rejected. "),
                    new Hyperlink(new Run("For help signing in, click here."))
                    {
                        NavigateUri = new Uri(HELP_GET_TOKEN_URI),
                    } },

                AeromuLoginStatus.BadRequest => new() {
                    new Run("The request Aeromu made was rejected by the selected plugin. This is a severe Aeromu bug.") },

                AeromuLoginStatus.TwoFactorRequired => new() {
                    new Run("Two-factor authentication is required. Enter the code below to finish signing in.") },

                AeromuLoginStatus.ServerError => new() {
                    new Run("There was an error connecting to the server. Please check your internet connection and firewall " +
                            "settings to ensure that Aeromu has access to the internet.") },

                _ => new() { new Run("An unknown error occurred. Please try again later.") }
            };

            var dialog = new Dialog("We can't sign you in", message, SystemIcons.Information);
            dialog.Owner = this;
            dialog.ShowDialog();
        }

        private void Hyperlink_RequestNavigate(object sender, System.Windows.Navigation.RequestNavigateEventArgs e)
        {
            Process.Start(new ProcessStartInfo(e.Uri.AbsoluteUri) { UseShellExecute = true });
            e.Handled = true;
        }

        private void Button_Click(object sender, RoutedEventArgs e)
        {
            // open the context menu
            Dropdown.PlacementTarget = (Button)sender;
            Dropdown.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
            Dropdown.IsOpen = true;
        }

        private void Available_Click(object sender, RoutedEventArgs e)
        {
            ViewModel.LoginStatus = "Available";
        }

        private void Busy_Click(object sender, RoutedEventArgs e)
        {
            ViewModel.LoginStatus = "Busy";
        }

        private void Away_Click(object sender, RoutedEventArgs e)
        {
            ViewModel.LoginStatus = "Away";
        }

        private void AppearsOffline_Click(object sender, RoutedEventArgs e)
        {
            ViewModel.LoginStatus = "Appear offline";
        }

        private void LoadOptions()
        {
            if (PluginManager.Plugins.Length == 0)
                PluginManager.Load();

            ViewModel.Plugins.Clear();
            foreach (global::Yggdrasil.ICore core in PluginManager.Plugins)
            {
                ViewModel.Plugins.Add(new LoginPluginOption
                {
                    InternalName = core.InternalName,
                    Name = core.Name,
                    Core = core,
                });
            }

            ViewModel.SelectedPlugin = ViewModel.Plugins.FirstOrDefault(plugin =>
                                           string.Equals(plugin.InternalName, "discord", StringComparison.OrdinalIgnoreCase))
                                       ?? ViewModel.Plugins.FirstOrDefault();
            RefreshMethods();
            Credential_Changed(this, new RoutedEventArgs());
        }

        private void RefreshMethods()
        {
            ViewModel.AuthenticationMethods.Clear();

            global::Yggdrasil.Models.AuthTypeInfo[]? authTypes = ViewModel.SelectedPlugin?.Core.AuthenticationTypes;
            if (authTypes is not null)
            {
                foreach (global::Yggdrasil.Models.AuthTypeInfo info in authTypes)
                {
                    ViewModel.AuthenticationMethods.Add(new LoginMethodOption
                    {
                        Method = info.AuthType,
                        Label = BuildMethodLabel(info),
                        UsernameLabel = string.IsNullOrWhiteSpace(info.CustomTextUsername) ? "Username" : info.CustomTextUsername,
                        PasswordLabel = BuildPasswordLabel(info),
                        CustomAuthLabel = info.CustomTextAuthType ?? "",
                        Url = info.Url ?? "",
                    });
                }
            }

            ViewModel.SelectedAuthenticationMethod = ViewModel.AuthenticationMethods.FirstOrDefault();
            UpdateMethodFields();
        }

        private string BuildMethodLabel(global::Yggdrasil.Models.AuthTypeInfo info)
        {
            return string.IsNullOrWhiteSpace(info.CustomTextAuthType)
                ? info.AuthType.ToString()
                : $"{info.AuthType} ({info.CustomTextAuthType})";
        }

        private string BuildPasswordLabel(global::Yggdrasil.Models.AuthTypeInfo info)
        {
            if (!string.IsNullOrWhiteSpace(info.CustomTextPassword))
                return info.CustomTextPassword;

            if (info.AuthType == global::Yggdrasil.Enumerations.AuthenticationMethod.Password)
                return "Password";

            if (info.AuthType == global::Yggdrasil.Enumerations.AuthenticationMethod.Token
                && !string.IsNullOrWhiteSpace(info.CustomTextAuthType))
                return info.CustomTextAuthType;

            return "";
        }

        private void Plugin_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            RefreshMethods();
            Credential_Changed(this, new RoutedEventArgs());
        }

        private async void Method_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            UpdateMethodFields();
            await LoadQrCodeAsync();
            Credential_Changed(this, new RoutedEventArgs());
        }

        private void UpdateMethodFields()
        {
            LoginMethodOption? method = ViewModel.SelectedAuthenticationMethod;
            ViewModel.UsernameLabel = method is null || string.IsNullOrWhiteSpace(method.UsernameLabel) ? "Username" : method.UsernameLabel;
            ViewModel.PasswordLabel = method?.PasswordLabel ?? "";
            ViewModel.HasSecondCredential = !string.IsNullOrWhiteSpace(ViewModel.PasswordLabel);
            ViewModel.IsQrCode = method?.Method == global::Yggdrasil.Enumerations.AuthenticationMethod.QRCode;
        }

        private async Task LoadQrCodeAsync()
        {
            if (!ViewModel.IsQrCode || ViewModel.SelectedPlugin is null)
            {
                ViewModel.QrCode = "";
                return;
            }

            try
            {
                ViewModel.QrCode = await ViewModel.SelectedPlugin.Core.GetQRCode();
            }
            catch (Exception ex)
            {
                ViewModel.QrCode = ex.Message;
            }
        }

        private void Credential_Changed(object sender, RoutedEventArgs e)
        {
            bool hasUsername = UsernameBox.Text.Length > 0;
            bool hasPassword = Password.Password.Length > 0;
            UsernamePlaceholder.Visibility = hasUsername ? Visibility.Hidden : Visibility.Visible;
            PasswordPlaceholder.Visibility = hasPassword ? Visibility.Hidden : Visibility.Visible;
            ViewModel.EditBoxHasContent = hasUsername || hasPassword || ViewModel.IsQrCode;
        }

        private void Password_PasswordChanged(object sender, RoutedEventArgs e)
        {
            if (Password.Password.Length == 0)
            {
                PasswordPlaceholder.Visibility = Visibility.Visible;
                ViewModel.EditBoxHasContent = false;
            }
            else
            {
                PasswordPlaceholder.Visibility = Visibility.Hidden;
                ViewModel.EditBoxHasContent = true;
            }
        }

        private TaskCompletionSource<string> mfaCompletionSource;

        private async void SignIn_Click(object sender, RoutedEventArgs e)
        {
            var app = (App)Application.Current;

            if (MFATextBoxParent.Visibility == Visibility.Visible)
            {
                ViewModel.NotLoggingIn = false;
                AeromuLoginStatus factorStatus = await app.SubmitTwoFactor(MFATextBox.Text);
                if (factorStatus == AeromuLoginStatus.Success)
                {
                    Close();
                    return;
                }
                ViewModel.NotLoggingIn = true;
                ShowErrorDialog(factorStatus);
                return;
            }

            if (ViewModel.SelectedPlugin is null || ViewModel.SelectedAuthenticationMethod is null)
                return;

            ViewModel.NotLoggingIn = false;
            bool rememberMe = RememberMe.IsChecked == true;
            UserStatus status = ViewModel.LoginStatus switch
            {
                "Available" => UserStatus.Online,
                "Busy" => UserStatus.DoNotDisturb,
                "Away" => UserStatus.Idle,
                "Appear offline" => UserStatus.Invisible,
                _ => UserStatus.Online
            };

            AeromuLoginStatus loginStatus = await app.BeginLogin(
                ViewModel.SelectedPlugin.InternalName,
                ViewModel.SelectedAuthenticationMethod.Method,
                UsernameBox.Text.Trim(),
                ViewModel.HasSecondCredential ? Password.Password : "",
                rememberMe,
                status);

            if (loginStatus == AeromuLoginStatus.Success)
            {
                Close();
                return;
            }

            ViewModel.NotLoggingIn = true;
            if (loginStatus == AeromuLoginStatus.TwoFactorRequired)
            {
                MFATextBoxParent.Visibility = Visibility.Visible;
                MFATextBox.Focus();
            }
            ShowErrorDialog(loginStatus);
        }

        /// <summary>
        /// Transforms a Discord token for consumption by removing surrounding information, such as
        /// whitespace and keywords from browser console such as "Authorization:".
        /// </summary>
        /// <remarks>
        /// This function was written because of many people coming into support channels to ask why
        /// their tokens weren't working, even when they copied it from their browser's developer tools.
        /// Turns out that they didn't understand how whitespace or other surrounding words needed to be
        /// removed, so we should just handle it on our end for their sake.
        /// </remarks>
        private string TransformTokenForConsumption(string originalToken)
        {
            string processedToken = originalToken.Replace("Authorization:", "", true, null)
                .Replace("\n", "")
                .Replace("\r", "")
                .Trim();
            return processedToken;
        }

        private async void OnClickLoginWithPassword(object sender, RoutedEventArgs e)
        {
            string ver = "";
            try
            {
                ver = CoreWebView2Environment.GetAvailableBrowserVersionString();
            }
            catch (Exception) { }
            if (string.IsNullOrEmpty(ver))
            {
                var dialog = new Dialog("Unsupported configuration", "This feature requires the WebView2 runtime to be installed on your computer.", SystemIcons.Information);
                dialog.Owner = this;
                dialog.ShowDialog();
                return;
            }
            DiscordLoginWV2 login = new DiscordLoginWV2();
            login.Owner = this;
            login.ShowDialog();
            var app = (App)Application.Current;
            // login using login.Token
            if (string.IsNullOrEmpty(login.Token)) return;
            ViewModel.NotLoggingIn = false;
            bool rememberMe = RememberMe.IsChecked == true;
            UserStatus status = ViewModel.LoginStatus switch
            {
                "Available" => UserStatus.Online,
                "Busy" => UserStatus.DoNotDisturb,
                "Away" => UserStatus.Idle,
                "Appear offline" => UserStatus.Invisible,
                _ => UserStatus.Online
            };

            AeromuLoginStatus loginStatus = login.Succeeded
                ? await app.BeginLogin(login.Token, rememberMe, status)
                : AeromuLoginStatus.UnknownFailure;

            if (loginStatus != AeromuLoginStatus.Success)
            {
                ViewModel.NotLoggingIn = true;

                var dialog = new Dialog("We can't sign you in", new List<Inline>() {
                    new Run("An error occurred attempting to use embedded login. "),
                    new Hyperlink(new Run("For help signing in, click here."))
                    {
                        NavigateUri = new Uri(HELP_GET_TOKEN_URI)
                    },
                }, SystemIcons.Information);

                dialog.Owner = this;
                dialog.ShowDialog();
            }
        }

        private void PART_GetHelpLoggingInHyperlink_Click(object sender, RoutedEventArgs e)
        {
            Process.Start(new ProcessStartInfo(HELP_LOGON_URI) { UseShellExecute = true });
            e.Handled = true;
        }

        private void OnClickResetPasswordLink(object sender, System.Windows.Navigation.RequestNavigateEventArgs e)
        {
            Dialog dialog = new("Reset password",
                new List<Inline>
                {
                    new Run("You cannot reset your password from the Aeromu client. "),
                    new Hyperlink(new Run("Please open your protocol's website to change your password."))
                    {
                        NavigateUri = new Uri(HELP_LOGON_URI)
                    }
                },
                SystemIcons.Information
            );
            dialog.Owner = this;
            dialog.ShowDialog();
        }

        /// <summary>
        /// Ensure that we can send multiline input to the token input box without it being clipped
        /// to only the first line.
        /// </summary>
        private void OnPasteIntoTokenInputBox(object sender, DataObjectPastingEventArgs e)
        {
            bool isText = e.SourceDataObject.GetDataPresent(DataFormats.UnicodeText, true);
            if (!isText)
                return;

            string? text = e.SourceDataObject.GetData(DataFormats.UnicodeText) as string;
            if (string.IsNullOrEmpty(text))
                return;

            text = text.Replace("\r", " ").Replace("\n", " ");

            DataObject d = new DataObject();
            d.SetData(DataFormats.Text, text);
            e.DataObject = d;
        }
    }
}
