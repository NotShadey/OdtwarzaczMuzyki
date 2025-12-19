using System;
using System.Globalization;
using System.IO;
using System.Windows.Data;
using System.Windows.Media.Imaging;
using TagLib;

namespace MuzykaApp.Converters
{
    public class StringToImageSourceConverter : IValueConverter
    {
    

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            try
            {
                if (value == null) return GetDefaultImage(parameter);

                var s = value as string;
                if (string.IsNullOrWhiteSpace(s)) return GetDefaultImage(parameter);

                if (System.IO.File.Exists(s))
                {
                    var cover = GetCoverFromFile(s);
                    if (cover != null)
                        return cover;

                    var ext = Path.GetExtension(s).ToLower();
                    if (ext == ".jpg" || ext == ".png" || ext == ".bmp" || ext == ".gif")
                    {
                        return LoadBitmap(s);
                    }
                }

                if (Uri.TryCreate(s, UriKind.Absolute, out var uri) &&
                    (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
                {
                    return LoadBitmap(s);
                }

                return GetDefaultImage(parameter);
            }
            catch
            {
                return GetDefaultImage(parameter);
            }
        }

        private BitmapImage GetCoverFromFile(string filePath)
        {
            try
            {
                var file = TagLib.File.Create(filePath);
                if (file.Tag.Pictures.Length > 0)
                {
                    var pic = file.Tag.Pictures[0];
                    using var ms = new MemoryStream(pic.Data.Data);
                    var bi = new BitmapImage();
                    bi.BeginInit();
                    bi.CacheOption = BitmapCacheOption.OnLoad;
                    bi.StreamSource = ms;
                    bi.EndInit();
                    bi.Freeze();
                    return bi;
                }
                else
                {
                    return null;

                }
            }
            catch
            {
            }

            return null;
        }

        private BitmapImage LoadBitmap(string pathOrUri)
        {
            var bi = new BitmapImage();
            bi.BeginInit();
            bi.CacheOption = BitmapCacheOption.OnLoad;
            bi.UriSource = new Uri(System.IO.Path.GetFullPath(pathOrUri), UriKind.Absolute);
            bi.EndInit();
            bi.Freeze();
            return bi;
        }

        private BitmapImage GetDefaultImage(object parameter)
        {
            if (parameter == null) return LoadPackBitmap("Img/TakWyszlo.jpg");
            var path = parameter as string;
            if (string.IsNullOrWhiteSpace(path)) return null;
            if (!System.IO.File.Exists(path)) return null;
            return LoadBitmap(path);
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            return Binding.DoNothing;
        }
        private BitmapImage LoadPackBitmap(string relativePath)
        {
            var uri = new Uri($"pack://application:,,,/{relativePath}", UriKind.Absolute);
            var bi = new BitmapImage();
            bi.BeginInit();
            bi.CacheOption = BitmapCacheOption.OnLoad;
            bi.UriSource = uri;
            bi.EndInit();
            bi.Freeze();
            return bi;
        }

    }
}
