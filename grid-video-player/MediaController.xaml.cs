using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;

namespace GridPlayer
{
    /// <summary>
    /// MediaController.xaml の相互作用ロジック
    /// </summary>
    public partial class MediaController : UserControl
    {
        public event EventHandler mediaStop = (sender, e) => { };
        private MediaPlayer? player;
        private readonly DispatcherTimer _timer;
        private bool _isDragging;
        private bool _isPointerSeeking;

        public bool IsSeeking => _isDragging || _isPointerSeeking;

        public MediaController()
        {
            InitializeComponent();
            _timer = new DispatcherTimer
            {
                Interval = TimeSpan.FromSeconds(0.1)
            };
            _timer.Tick += timer_Tick;

            seekSlider.AddHandler(Thumb.DragStartedEvent, new DragStartedEventHandler(SeekSlider_DragStarted));
            seekSlider.AddHandler(Thumb.DragCompletedEvent, new DragCompletedEventHandler(SeekSlider_DragCompleted));
        }

        public void setMedia(MediaPlayer player)
        {
            if (this.player != null)
            {
                this.player.MediaEnded -= mediaEnded;
                this.player.MediaFailed -= mediaFailed;
            }

            this.player = player;
            this.player.MediaEnded += mediaEnded;
            this.player.MediaFailed += mediaFailed;

            _timer.Start();
            play();
        }

        private void timer_Tick(object? sender, EventArgs e)
        {
            if (player == null) return;

            if (player.HasDuration && player.Duration > 0)
            {
                var nowSec = IsSeeking ? seekSlider.Value * player.Duration : player.Position;
                var totalSec = player.Duration;

                if (!IsSeeking)
                {
                    var progress = nowSec / totalSec;
                    if (!double.IsNaN(progress) && !double.IsInfinity(progress))
                    {
                        seekSlider.Value = Math.Clamp(progress, 0, 1);
                    }
                }

                timeText.Text = string.Format("{0:mm\\:ss} / {1:mm\\:ss}", TimeSpan.FromSeconds(nowSec), TimeSpan.FromSeconds(totalSec));
            }

            if (player.IsPlaying && player.HasEnded)
            {
                onMediaEnded();
            }
        }

        public void play()
        {
            if (player != null)
            {
                player.Play();
                playButton.Visibility = Visibility.Collapsed;
                pauseButton.Visibility = Visibility.Visible;
            }
        }

        public void pause()
        {
            if (player != null)
            {
                player.Pause();
                playButton.Visibility = Visibility.Visible;
                pauseButton.Visibility = Visibility.Collapsed;
            }
        }

        private void playButton_Click(object sender, RoutedEventArgs e)
        {
            play();
            e.Handled = true;
        }

        private void pauseButton_Click(object sender, RoutedEventArgs e)
        {
            pause();
            e.Handled = true;
        }

        private void stopButton_Click(object sender, RoutedEventArgs e)
        {
            _timer.Stop();
            mediaStop?.Invoke(this, EventArgs.Empty);
            e.Handled = true;
        }

        private void mediaEnded(object? sender, EventArgs e)
        {
            onMediaEnded();
        }

        private void onMediaEnded()
        {
            if (player != null)
            {
                player.Restart();
                playButton.Visibility = Visibility.Collapsed;
                pauseButton.Visibility = Visibility.Visible;
            }
        }

        private void mediaFailed(object? sender, Exception e)
        {
            Debug.WriteLine($"Media failed: {e.Message}");
        }

        private void SeekSlider_DragStarted(object sender, DragStartedEventArgs e)
        {
            _isDragging = true;
        }

        private void SeekSlider_DragCompleted(object sender, DragCompletedEventArgs e)
        {
            _isDragging = false;
            ApplySeek(seekSlider.Value);
        }

        private void seekSlider_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            _isPointerSeeking = true;
        }

        private void seekSlider_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (_isPointerSeeking)
            {
                _isPointerSeeking = false;
                ApplySeek(seekSlider.Value);
            }
        }

        private void seekSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (IsSeeking)
            {
                ApplySeek(e.NewValue);
            }
        }

        private void ApplySeek(double normalizedValue)
        {
            if (player != null && player.HasDuration && player.Duration > 0)
            {
                var targetSec = Math.Clamp(normalizedValue, 0, 1) * player.Duration;
                player.Position = targetSec;
                timeText.Text = string.Format("{0:mm\\:ss} / {1:mm\\:ss}", TimeSpan.FromSeconds(targetSec), TimeSpan.FromSeconds(player.Duration));
            }
        }

        private void UserControl_MouseDown(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;
        }
    }
}
