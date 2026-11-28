using System.Globalization;
using System.IO;
using System.Windows.Data;
using System.Windows;
using System.Windows.Media.Imaging;

namespace Aeromu.Helpers
{
    public class ImageConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is byte[] bytes)
                return bytes.Length > 0 ? LoadImage(bytes) : DependencyProperty.UnsetValue;

            if (value is string uri)
            {
                if (string.IsNullOrWhiteSpace(uri)) return DependencyProperty.UnsetValue;
                if (uri.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
                {
                    int separator = uri.IndexOf(',');
                    if (separator < 0) return DependencyProperty.UnsetValue;
                    return LoadImage(System.Convert.FromBase64String(uri[(separator + 1)..]));
                }
                return new BitmapImage(new Uri(uri));
            }

            return value ?? DependencyProperty.UnsetValue;
        }

        private static BitmapImage LoadImage(byte[] bytes)
        {
            BitmapImage image = new();
            using MemoryStream stream = new(bytes);
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.StreamSource = stream;
            image.EndInit();
            image.Freeze();
            return image;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            // According to https://msdn.microsoft.com/en-us/library/system.windows.data.ivalueconverter.convertback(v=vs.110).aspx#Anchor_1
            // (kudos Scott Chamberlain), if you do not support a conversion 
            // back you should return a Binding.DoNothing or a 
            // DependencyProperty.UnsetValue
            return Binding.DoNothing;
        }
    }
}