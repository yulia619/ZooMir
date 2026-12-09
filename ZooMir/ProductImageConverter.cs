using System;
using System.Globalization;
using System.Windows.Data;

namespace ZooMir
{
    public class ProductImageConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            try
            {
                string relativePath = System.Convert.ToString(value);

                return ImageStorage.LoadBitmap(ImageStorage.Resolve(relativePath));
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(ex);
                return null;
            }
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotSupportedException();
        }
    }
}