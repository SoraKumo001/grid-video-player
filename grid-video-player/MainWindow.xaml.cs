using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Microsoft.Win32;


namespace GridPlayer
{
    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    /// 
    public partial class MainWindow : Window
    {
        private bool isFullScreen = false;
        private Settings settings;
        private double ratio = 16.0 / 9.0;
        private readonly DispatcherTimer _cursorHideTimer = new();
        public MainWindow()
        {
            InitializeComponent();
            settings = ((App)Application.Current).settings;
            DataContext = settings.windowStatus;

            _cursorHideTimer.Interval = TimeSpan.FromSeconds(2);
            _cursorHideTimer.Tick += CursorHideTimer_Tick;

            appController.AddFilesRequested += (s, e) => OpenAddFilesDialog();
            appController.TogglePlayPauseRequested += (s, e) => TogglePlayPauseAll();
            appController.SyncToStartRequested += (s, e) => SyncAllToStart();
            appController.ToggleHelpRequested += (s, e) => ToggleShortcutOverlay();
        }
        private ObservableCollection<MediaData> mediaDatas { get { return settings.mediaList[0].mediaData; } }



        private void Window_DragEnter(object sender, DragEventArgs e)
        {
            e.Effects = DragDropEffects.All;
        }
        private void Window_Drop(object sender, DragEventArgs e)
        {
            var dropFiles = e.Data.GetData(System.Windows.DataFormats.FileDrop) as string[];
            if (dropFiles == null) return;
            var mediaFiles = MediaFileHelper.GetAllMediaFiles(dropFiles);
            foreach (var file in mediaFiles)
            {
                mediaDatas.Add(new MediaData(file, 0));
            }

        }
        private void updateMedia()
        {
            var mediaPlayers = new MediaPlayer?[grid.Children.Count];
            grid.Children.CopyTo(mediaPlayers, 0);

            var newList = new List<MediaPlayer?>();
            foreach (var media in mediaDatas)
            {
                var index = Array.FindIndex(mediaPlayers, (v) => v != null && v.Path == media.path);
                if (index >= 0)
                {
                    newList.Add(mediaPlayers[index]);
                    mediaPlayers[index] = null;
                }
                else
                {
                    var mediaPlayer = createMedia(media.path, media.position);
                    newList.Add(mediaPlayer);
                }
            }
            for (var i = 0; i < newList.Count; i++)
            {
                if (i >= grid.Children.Count)
                {
                    grid.Children.Insert(i, newList[i]);
                }
                else
                {
                    var child = (MediaPlayer)grid.Children[i];
                    if (child.Path != newList[i]?.Path)
                    {
                        if (newList[i]?.Parent != null)
                            grid.Children.Remove(newList[i]);
                        grid.Children.Insert(i, newList[i]);
                    }
                }
            }
            if (grid.Children.Count > newList.Count)
            {
                grid.Children.RemoveRange(newList.Count, grid.Children.Count - newList.Count);
            }
            emptyState.Visibility = grid.Children.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            layout();
        }
        private MediaPlayer createMedia(string path, double position)
        {
            var mediaPlayer = new MediaPlayer();
            mediaPlayer.mediaStop += mediaStop;
            mediaPlayer.mediaOpen += mediaOpen;
            mediaPlayer.SoloRequested += MediaPlayer_SoloRequested;
            mediaPlayer.play(path);
            mediaPlayer.Position = position;
            return mediaPlayer;

        }

        private void MediaPlayer_SoloRequested(object? sender, EventArgs e)
        {
            if (sender is not MediaPlayer target) return;
            settings.appStatus.IsMute = false;
            foreach (var child in grid.Children)
            {
                if (child is MediaPlayer mp)
                {
                    mp.IsLocalMuted = mp != target;
                }
            }
        }

        private void OpenAddFilesDialog()
        {
            var dialog = new OpenFileDialog
            {
                Multiselect = true,
                Title = "Select Media Files",
                Filter = "Media Files|*.mp4;*.m4v;*.mov;*.avi;*.wmv;*.mkv;*.flv;*.mpg;*.mpeg;*.ts;*.webm;*.jpg;*.jpeg;*.png;*.gif;*.bmp;*.webp|All Files|*.*"
            };
            if (dialog.ShowDialog(this) == true)
            {
                var mediaFiles = MediaFileHelper.GetAllMediaFiles(dialog.FileNames);
                foreach (var file in mediaFiles)
                {
                    mediaDatas.Add(new MediaData(file, 0));
                }
            }
        }

        private void TogglePlayPauseAll()
        {
            if (grid.Children.Count == 0) return;

            bool isPlay = false;
            foreach (MediaPlayer p in grid.Children)
            {
                if (p.IsPlaying)
                {
                    isPlay = true;
                    break;
                }
            }
            foreach (MediaPlayer p in grid.Children)
            {
                if (isPlay)
                {
                    p.Pause();
                }
                else
                {
                    p.Play();
                }
            }
            ShowOsd(isPlay ? "一時停止" : "再生");
        }

        private void SyncAllToStart()
        {
            if (grid.Children.Count == 0) return;

            foreach (MediaPlayer p in grid.Children)
            {
                if (p.HasDuration)
                {
                    p.Position = 0;
                }
                else
                {
                    p.Restart();
                }
            }
            ShowOsd("先頭に同期 (00:00)");
        }

        private void ShowOsd(string message)
        {
            osdText.Text = message;
            if (Resources["OsdFadeStoryboard"] is Storyboard sb)
            {
                sb.Begin(this, true);
            }
        }
        private void layout()
        {
            var count = grid.Children.Count;
            if (count == 0) return;

            var dimensions = GridLayoutCalculator.CalculateOptimalGrid(count, grid.ActualWidth, grid.ActualHeight, ratio);

            // 2. Clear and recreate definitions
            grid.ColumnDefinitions.Clear();
            for (var i = 0; i < dimensions.Columns; i++) grid.ColumnDefinitions.Add(new ColumnDefinition());
            grid.RowDefinitions.Clear();
            for (var i = 0; i < dimensions.Rows; i++) grid.RowDefinitions.Add(new RowDefinition());

            // 3. Place items with Span logic to fill gaps
            var placements = GridLayoutCalculator.CalculatePlacements(count, dimensions);
            double gridCenterX = dimensions.Columns / 2.0;
            double gridCenterY = dimensions.Rows / 2.0;

            for (var i = 0; i < count; i++)
            {
                var control = grid.Children[i];
                var placement = placements[i];

                Grid.SetRow(control, placement.Row);
                Grid.SetColumn(control, placement.Column);
                Grid.SetRowSpan(control, placement.RowSpan);
                Grid.SetColumnSpan(control, placement.ColumnSpan);

                if (control is MediaPlayer mp)
                {
                    double colCenter = placement.Column + placement.ColumnSpan / 2.0;
                    double rowCenter = placement.Row + placement.RowSpan / 2.0;

                    var hAlign = Math.Abs(colCenter - gridCenterX) < 0.01
                        ? HorizontalAlignment.Center
                        : (colCenter < gridCenterX ? HorizontalAlignment.Right : HorizontalAlignment.Left);
                    var vAlign = Math.Abs(rowCenter - gridCenterY) < 0.01
                        ? VerticalAlignment.Center
                        : (rowCenter < gridCenterY ? VerticalAlignment.Bottom : VerticalAlignment.Top);

                    mp.SetContentAlignment(hAlign, vAlign);
                }
            }
        }


        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            try
            {
                Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.High;
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Failed to set priority class: {ex.Message}");
            }

            mediaDatas.CollectionChanged += MediaDatas_CollectionChanged;
            updateMedia();
        }

        private void MediaDatas_CollectionChanged(object? sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs e)
        {
            updateMedia();
        }

        private void mediaStop(object? sender, EventArgs e)
        {
            if (sender != null)
            {
                int i;
                for (i = 0; i < grid.Children.Count && grid.Children[i] != sender; i++) ;
                mediaDatas.RemoveAt(i);
                grid.Children.Remove((UIElement)sender);
                emptyState.Visibility = grid.Children.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
                layout();
            }
        }
        private void mediaOpen(object? sender, EventArgs e)
        {

            if (grid.Children.Count > 0 && sender != null)
            {
                var ratio = 0.0;
                var count = 0;
                foreach (MediaPlayer player in grid.Children)
                {
                    if (player.NaturalWidth > 0 && player.NaturalHeight > 0)
                    {
                        ratio += player.NaturalWidth / player.NaturalHeight;
                        count++;
                    }
                }
                if (count > 0)
                {
                    ratio /= count;
                    this.ratio = ratio;
                    layout();
                }
            }
        }
        private void setScreenMode(bool isFullScreen)
        {
            if (isFullScreen)
            {
                WindowStyle = WindowStyle.None;
                WindowState = WindowState.Maximized;
                _cursorHideTimer.Start();
            }
            else
            {
                WindowStyle = WindowStyle.SingleBorderWindow;
                WindowState = WindowState.Normal;
                _cursorHideTimer.Stop();
                Cursor = Cursors.Arrow;
            }
            this.isFullScreen = isFullScreen;
        }

        private void CursorHideTimer_Tick(object? sender, EventArgs e)
        {
            if (!isFullScreen)
            {
                _cursorHideTimer.Stop();
                Cursor = Cursors.Arrow;
                return;
            }

            if (appController.IsMouseOver) return;
            foreach (var child in grid.Children)
            {
                if (child is MediaPlayer mp && mp.IsSeeking) return;
            }

            Cursor = Cursors.None;
            _cursorHideTimer.Stop();
        }

        private void Window_MouseDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ClickCount > 1)
            {
                setScreenMode(!isFullScreen);
            }

        }

        private void Window_MouseMove(object sender, MouseEventArgs e)
        {
            if (isFullScreen)
            {
                Cursor = Cursors.Arrow;
                _cursorHideTimer.Stop();
                _cursorHideTimer.Start();
            }
            appController.active();
        }


        private void Window_Closing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            for (var i = 0; i < grid.Children.Count; i++)
            {
                settings.mediaList[0].mediaData[i].position = ((MediaPlayer)grid.Children[i]).Position;
            }
        }

        private void Window_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            layout();
        }

        private void Window_KeyDown(object sender, KeyEventArgs e)
        {
            switch (e.Key)
            {
                case Key.F:
                    setScreenMode(!isFullScreen);
                    break;
                case Key.Space:
                    TogglePlayPauseAll();
                    break;
                case Key.Right:
                    foreach (MediaPlayer p in grid.Children)
                    {
                        if (p.HasDuration)
                            p.Position += 10;
                    }
                    if (grid.Children.Count > 0) ShowOsd("+10秒");
                    break;
                case Key.Left:
                    foreach (MediaPlayer p in grid.Children)
                    {
                        if (p.HasDuration)
                            p.Position -= 10;
                    }
                    if (grid.Children.Count > 0) ShowOsd("-10秒");
                    break;
                case Key.Up:
                    settings.appStatus.Volume = Math.Min(settings.appStatus.Volume + 0.1, 1);
                    ShowOsd($"音量 {(int)Math.Round(settings.appStatus.Volume * 100)}%{(settings.appStatus.IsMute ? " (ミュート中)" : "")}");
                    break;
                case Key.Down:
                    settings.appStatus.Volume = Math.Max(settings.appStatus.Volume - 0.1, 0);
                    ShowOsd($"音量 {(int)Math.Round(settings.appStatus.Volume * 100)}%{(settings.appStatus.IsMute ? " (ミュート中)" : "")}");
                    break;
                case Key.F1:
                    ToggleShortcutOverlay();
                    break;
                case Key.Escape:
                    if (shortcutOverlay.Visibility == Visibility.Visible)
                    {
                        shortcutOverlay.Visibility = Visibility.Collapsed;
                    }
                    else if (isFullScreen)
                    {
                        setScreenMode(false);
                    }
                    break;
            }
        }

        private void ToggleShortcutOverlay()
        {
            shortcutOverlay.Visibility = shortcutOverlay.Visibility == Visibility.Visible
                ? Visibility.Collapsed
                : Visibility.Visible;
        }

        private void shortcutOverlay_MouseDown(object sender, MouseButtonEventArgs e)
        {
            shortcutOverlay.Visibility = Visibility.Collapsed;
        }

        private void shortcutCard_MouseDown(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;
        }

        private void closeShortcutOverlay_Click(object sender, RoutedEventArgs e)
        {
            shortcutOverlay.Visibility = Visibility.Collapsed;
        }
    }
}
