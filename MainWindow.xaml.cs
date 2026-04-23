using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using WinForms = System.Windows.Forms;
using MetadataExtractor;
using MetadataExtractor.Formats.Exif;
using System.Collections.Concurrent;

namespace FileSorterApp
{
    public partial class MainWindow : Window
    {
        public MainWindow()
        {
            InitializeComponent();
        }

        private void BrowseSource_Click(object sender, RoutedEventArgs e)
        {
            using (var dialog = new FolderBrowserDialog())
            {
                if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                {
                    SourcePathBox.Text = dialog.SelectedPath;
                }
            }
        }

        private void BrowseDest_Click(object sender, RoutedEventArgs e)
        {
            using (var dialog = new FolderBrowserDialog())
            {
                if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                {
                    DestPathBox.Text = dialog.SelectedPath;
                }
            }
        }

        private async void StartSorting_Click(object sender, RoutedEventArgs e)
        {
            string source = SourcePathBox.Text;
            string dest = DestPathBox.Text;

            if (!System.IO.Directory.Exists(source) || !System.IO.Directory.Exists(dest))
            {
                WinForms.MessageBox.Show("Invalid folder path.");
                return;
            }

            ProgressBar.Value = 0;
            StatusText.Text = "Processing...";

            await Task.Run(() => ProcessFiles(source, dest));

            StatusText.Text = "Completed!";
        }

        private void ProcessFiles(string source, string dest)
        {
            var files = System.IO.Directory.GetFiles(source, "*.*", SearchOption.AllDirectories);

            int total = files.Length;
            int count = 0;

            var imageExtensions = new[] { ".jpg", ".jpeg", ".png", ".heic" };
            var videoExtensions = new[] { ".mp4", ".avi", ".mov", ".mkv" };

            Parallel.ForEach(files, new ParallelOptions { MaxDegreeOfParallelism = Environment.ProcessorCount }, file =>
            {
                try
                {
                    string ext = Path.GetExtension(file).ToLower();

                    string mediaType = null;

                    if (imageExtensions.Contains(ext))
                        mediaType = "Photos";
                    else if (videoExtensions.Contains(ext))
                        mediaType = "Videos";
                    else
                        return; // Skip other files

                    DateTime date = GetFileDate(file, mediaType);

                    string yearFolder = Path.Combine(dest, mediaType, date.Year.ToString());
                    string monthFolderName = date.ToString("MM - MMMM");
                    string monthFolder = Path.Combine(yearFolder, monthFolderName);

                    System.IO.Directory.CreateDirectory(monthFolder);

                    string fileName = Path.GetFileName(file);
                    string destFile = Path.Combine(monthFolder, fileName);

                    destFile = GetUniqueFileName(destFile);

                    File.Move(file, destFile);
                }
                catch
                {
                    // Ignore problematic files
                }

                int current = System.Threading.Interlocked.Increment(ref count);

                Dispatcher.Invoke(() =>
                {
                    ProgressBar.Value = (double)current / total * 100;
                    StatusText.Text = $"Processed {current} of {total}";
                });
            });
        }
        private DateTime GetFileDate(string file, string mediaType)
        {
            try
            {
                if (mediaType == "Photos")
                {
                    var directories = ImageMetadataReader.ReadMetadata(file);

                    var subIfd = directories.OfType<ExifSubIfdDirectory>().FirstOrDefault();

                    if (subIfd != null && subIfd.TryGetDateTime(ExifDirectoryBase.TagDateTimeOriginal, out DateTime dateTaken))
                    {
                        return dateTaken;
                    }
                }
            }
            catch
            {
                // Ignore EXIF errors
            }

            // Fallback for videos or failed EXIF
            try
            {              

                var creationDate = File.GetCreationTime(file);
                var writeDate = File.GetLastWriteTime(file);

                // 1. Handle the "Invalid/Year < 1900" case
                // 2. Or return whichever is genuinely the "oldest" timestamp
                var finalDate = (creationDate.Year < 1900 || writeDate < creationDate)
                                ? writeDate
                                : creationDate;

                return finalDate;
            }
            catch
            {
                return DateTime.Now;
            }
        }

        private string GetUniqueFileName(string path)
        {
            if (!File.Exists(path))
                return path;

            string dir = Path.GetDirectoryName(path);
            string name = Path.GetFileNameWithoutExtension(path);
            string ext = Path.GetExtension(path);

            int i = 1;
            string newPath;

            do
            {
                newPath = Path.Combine(dir, $"{name}_{i}{ext}");
                i++;
            }
            while (File.Exists(newPath));

            return newPath;
        }
    }
}