using System;
using System.IO;
using System.Windows.Media.Imaging;

namespace ZooMir
{
    public static class ImageStorage
    {
        public static string StorageDirectory
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ZooMir", "Images"); }
        }

        public static string Resolve(string imagePath)
        {
            if (string.IsNullOrWhiteSpace(imagePath))
                return null;

            string normalized = imagePath.Replace('\\', '/');

            if (!normalized.StartsWith("Images/", StringComparison.OrdinalIgnoreCase))
                return null;

            string fileName = normalized.Substring(7);

            if (string.IsNullOrWhiteSpace(fileName) || fileName == "." || fileName == ".." || fileName != Path.GetFileName(fileName) || fileName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                return null;

            string storedPath = Path.Combine(StorageDirectory, fileName);

            if (File.Exists(storedPath))
                return storedPath;

            string applicationPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Images", fileName);

            return File.Exists(applicationPath) ? applicationPath : null;
        }

        public static BitmapImage LoadBitmap(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
                return null;

            BitmapImage image = new BitmapImage();

            using (FileStream stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                image.BeginInit();
                image.CacheOption = BitmapCacheOption.OnLoad;
                image.StreamSource = stream;
                image.EndInit();
            }

            image.Freeze();

            return image;
        }

        public static string CreateRelativePath(string sourceFile)
        {
            string extension = Path.GetExtension(sourceFile).ToLowerInvariant();

            if (extension != ".jpg" && extension != ".jpeg" && extension != ".png")
                throw new InvalidOperationException("Допустимые форматы: JPG, JPEG и PNG.");

            return "Images/" + Guid.NewGuid().ToString("N") + extension;
        }

        public static string Save(string sourceFile, string relativePath)
        {
            FileInfo file = new FileInfo(sourceFile);

            if (!file.Exists || file.Length <= 0 || file.Length > 10 * 1024 * 1024)
                throw new InvalidOperationException("Размер фотографии не должен превышать 10 МБ.");

            if (LoadBitmap(sourceFile) == null)
                throw new InvalidOperationException("Не удалось прочитать изображение.");

            string fileName = Path.GetFileName(relativePath);

            if (relativePath != "Images/" + fileName || fileName == "." || fileName == "..")
                throw new InvalidOperationException("Некорректное имя изображения.");

            Directory.CreateDirectory(StorageDirectory);

            string destination = Path.Combine(StorageDirectory, fileName);

            File.Copy(sourceFile, destination, false);

            return destination;
        }

        public static void DeleteCreatedFile(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath))
                return;

            string fullPath = Path.GetFullPath(filePath);
            string root = Path.GetFullPath(StorageDirectory).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;

            if (fullPath.StartsWith(root, StringComparison.OrdinalIgnoreCase) && File.Exists(fullPath))
                File.Delete(fullPath);
        }
    }
}