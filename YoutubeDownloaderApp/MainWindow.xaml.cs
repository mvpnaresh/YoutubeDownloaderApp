using Microsoft.Win32;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;
using YoutubeExplode;
using YoutubeExplode.Converter;
using YoutubeExplode.Videos;
using YoutubeExplode.Videos.Streams;
using static System.Net.WebRequestMethods;



namespace YoutubeDownloaderApp
{
    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    public partial class MainWindow : Window
    {
        private YoutubeClient youtube;
        private string currentVideoTitle = "";

        public MainWindow()
        {
            InitializeComponent();
            youtube = new YoutubeClient();
        }

        private async void btnFetchInfo_Click(object sender, RoutedEventArgs e)
        {
            string url = txtUrl.Text.Trim();
            if (string.IsNullOrEmpty(url))
            {
                MessageBox.Show("Please enter a YouTube URL.");
                return;
            }

            await LoadVideoMeta(url);
        }

        private async Task LoadVideoMeta(string url)
        {
            try
            {
                lblStatus.Text = "Fetching video info...";
                var video = await youtube.Videos.GetAsync(url);

                currentVideoTitle = video.Title;
                lblTitle.Text = $"Title: {video.Title}";
                lblChannel.Text = $"Channel: {video.Author.ChannelTitle}";
                lblDuration.Text = $"Duration: {video.Duration?.ToString(@"hh\:mm\:ss")}";

                // Load thumbnail
                var thumbnailUrl = video.Thumbnails.OrderByDescending(t => t.Resolution.Width).First().Url;

                using var http = new HttpClient();
                var imgBytes = await http.GetByteArrayAsync(thumbnailUrl);
                using var ms = new MemoryStream(imgBytes);
                var img = new BitmapImage();
                img.BeginInit();
                img.StreamSource = ms;
                img.CacheOption = BitmapCacheOption.OnLoad;
                img.EndInit();
                picThumbnail.Source = img;

                lblStatus.Text = "Video info loaded!";
            }
            catch (Exception ex)
            {
                lblStatus.Text = "Error: " + ex.Message;
            }
        }

        private async void btnDownload_Click(object sender, RoutedEventArgs e)
        {
            string url = txtUrl.Text.Trim();

            if (string.IsNullOrEmpty(url))
            {
                MessageBox.Show("Please enter a YouTube URL.");
                return;
            }

            await LoadVideoMeta(url);

            try
            {
                lblStatus.Text = "Fetching stream info...";
                progressBar.Value = 0;

                var manifest = await youtube.Videos.Streams.GetManifestAsync(url);
                var bestAudio = manifest.GetAudioOnlyStreams()
                                        .OrderByDescending(s => s.Bitrate)
                                        .FirstOrDefault();

                if (bestAudio == null)
                {
                    lblStatus.Text = "No audio stream found!";
                    return;
                }

                // Default filename with correct extension (e.g. .webm / .m4a)
                string defaultExt = bestAudio.Container.Name;
                SaveFileDialog saveFileDialog = new SaveFileDialog
                {
                    Filter = $"{defaultExt.ToUpper()} files (*.{defaultExt})|*.{defaultExt}|All files (*.*)|*.*",
                    Title = "Save Audio File As",
                    FileName = string.IsNullOrEmpty(currentVideoTitle)
                                ? $"downloaded_audio.{defaultExt}"
                                : $"{currentVideoTitle}.{defaultExt}"
                };

                if (saveFileDialog.ShowDialog() != true)
                {
                    lblStatus.Text = "Download canceled.";
                    return;
                }

                var progress = new Progress<double>(p =>
                {
                    Dispatcher.Invoke(() =>
                    {
                        progressBar.Value = p * 100;
                        lblStatus.Text = $"Downloading... {p:P0}";
                    });
                });

                // Direct download of audio stream (no FFmpeg needed)
                await youtube.Videos.Streams.DownloadAsync(bestAudio, saveFileDialog.FileName, progress);

                lblStatus.Text = $"Download complete: {saveFileDialog.FileName}";
            }
            catch (Exception ex)
            {
                lblStatus.Text = "Error: " + ex.Message;
            }
        }
    }
}