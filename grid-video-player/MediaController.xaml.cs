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
        public event EventHandler? SoloRequested;

        private static readonly double[] SpeedSteps = { 1.0, 1.5, 2.0, 0.5 };
        private int _speedIndex;

        private MediaPlayer? player;
        private readonly DispatcherTimer _timer;
        private bool _isDragging;
        private bool _isPointerSeeking;
        private bool _isProgrammaticUpdate;

        public bool IsSeeking => _isDragging || _isPointerSeeking;

        public MediaController()
        {
            InitializeComponent();
            _timer = new DispatcherTimer
            {
                Interval = TimeSpan.FromSeconds(0.1)
            };
            _timer.Tick += timer_Tick;

            seekSlider.AddHandler(Thumb.DragStartedEvent, new DragStartedEventHandler(SeekSlider_DragStarted), true);
            seekSlider.AddHandler(Thumb.DragCompletedEvent, new DragCompletedEventHandler(SeekSlider_DragCompleted), true);
            seekSlider.AddHandler(PreviewMouseLeftButtonDownEvent, new MouseButtonEventHandler(seekSlider_PreviewMouseLeftButtonDown), true);
            seekSlider.AddHandler(PreviewMouseLeftButtonUpEvent, new MouseButtonEventHandler(seekSlider_PreviewMouseLeftButtonUp), true);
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

        public void SyncPlayState(bool isPlaying)
        {
            playButton.Visibility = isPlaying ? Visibility.Collapsed : Visibility.Visible;
            pauseButton.Visibility = isPlaying ? Visibility.Visible : Visibility.Collapsed;
        }

        public void SetFilename(string filename)
        {
            filenameText.Text = filename;
        }

        public void UpdateMuteState(bool isLocalMuted)
        {
            muteIconOn.Visibility = isLocalMuted ? Visibility.Collapsed : Visibility.Visible;
            muteIconOff.Visibility = isLocalMuted ? Visibility.Visible : Visibility.Collapsed;
            muteButton.ToolTip = isLocalMuted ? "Unmute This Player" : "Mute This Player";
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
                        _isProgrammaticUpdate = true;
                        try
                        {
                            seekSlider.Value = Math.Clamp(progress, 0, 1);
                        }
                        finally
                        {
                            _isProgrammaticUpdate = false;
                        }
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
            }
        }

        public void pause()
        {
            if (player != null)
            {
                player.Pause();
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

        private void muteButton_Click(object sender, RoutedEventArgs e)
        {
            if (player != null)
            {
                player.IsLocalMuted = !player.IsLocalMuted;
            }
            e.Handled = true;
        }

        private void soloButton_Click(object sender, RoutedEventArgs e)
        {
            SoloRequested?.Invoke(this, EventArgs.Empty);
            e.Handled = true;
        }

        private void speedButton_Click(object sender, RoutedEventArgs e)
        {
            _speedIndex = (_speedIndex + 1) % SpeedSteps.Length;
            var speed = SpeedSteps[_speedIndex];
            speedText.Text = $"{speed:0.0}x";
            if (player != null)
            {
                player.SpeedRatio = speed;
            }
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
                SyncPlayState(true);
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
            if (!_isProgrammaticUpdate)
            {
                ApplySeek(e.NewValue);
            }
        }

        private void seekSlider_MouseMove(object sender, MouseEventArgs e)
        {
            if (player != null && player.HasDuration && player.Duration > 0 && seekSlider.ActualWidth > 0)
            {
                var pos = e.GetPosition(seekSlider);
                var ratio = Math.Clamp(pos.X / seekSlider.ActualWidth, 0, 1);
                var targetSec = ratio * player.Duration;
                seekPreviewToolTip.Content = string.Format("{0:mm\\:ss}", TimeSpan.FromSeconds(targetSec));
                seekPreviewToolTip.Visibility = Visibility.Visible;
                seekPreviewToolTip.IsOpen = true;
            }
            else
            {
                seekPreviewToolTip.Visibility = Visibility.Collapsed;
                seekPreviewToolTip.IsOpen = false;
            }
        }

        private void seekSlider_MouseLeave(object sender, MouseEventArgs e)
        {
            seekPreviewToolTip.IsOpen = false;
            seekPreviewToolTip.Visibility = Visibility.Collapsed;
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
