using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using pr3_PCS.Services;

namespace pr3_PCS.Views
{
    public partial class MainWindow : Window
    {
        private HttpServerService? _serverService;
        private HttpClientService? _clientService;
        private MonitoringService? _monitoringService;
        private System.Windows.Threading.DispatcherTimer? _uiTimer;
        private bool _isInitialized;

        public MainWindow()
        {
            try
            {
                InitializeComponent();

                _monitoringService = new MonitoringService("logs.txt");
                _serverService = new HttpServerService(_monitoringService);
                _clientService = new HttpClientService();

                _serverService.OnServerLog += OnServerLogReceived;
                _monitoringService.OnLogUpdated += OnLogUpdated;

                _uiTimer = new System.Windows.Threading.DispatcherTimer();
                _uiTimer.Interval = TimeSpan.FromSeconds(1);
                _uiTimer.Tick += (s, e) => UpdateStats();
                _uiTimer.Start();

                TxtRequestBody.Text = "{\"message\": \"test\"}";

                _isInitialized = true;

                Closed += (s, e) => _serverService?.Stop();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка при запуске:\n{ex}", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void StartServer_Click(object sender, RoutedEventArgs e)
        {
            if (_serverService == null) return;

            if (int.TryParse(TxtPort.Text, out int port) && port > 0 && port < 65536)
            {
                _serverService.Start(port);
                TxtServerStatus.Text = $"Сервер запущен на порту {port}";
                TxtServerStatus.Foreground = Brushes.Green;
            }
            else
            {
                MessageBox.Show("Введите корректный порт (1-65535).", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void StopServer_Click(object sender, RoutedEventArgs e)
        {
            _serverService?.Stop();
            TxtServerStatus.Text = "Сервер не запущен";
            TxtServerStatus.Foreground = Brushes.Gray;
        }

        private void OnServerLogReceived(string message)
        {
            Dispatcher.Invoke(() =>
            {
                TxtServerLogs.AppendText(message + Environment.NewLine);
                TxtServerLogs.ScrollToEnd();
                RefreshFilteredLogs();
            });
        }

        private void OnLogUpdated()
        {
            Dispatcher.Invoke(() => RefreshFilteredLogs());
        }

        private void UpdateStats()
        {
            if (_monitoringService == null || _serverService == null) return;

            var stats = _monitoringService.Stats;
            TxtGetCount.Text = stats.GetCount.ToString();
            TxtPostCount.Text = stats.PostCount.ToString();
            TxtUptime.Text = _serverService.IsRunning ? stats.Uptime : "00:00:00";
            DrawChart();
        }

        private void DrawChart()
        {
            if (_monitoringService == null) return;

            ChartCanvas.Children.Clear();
            var data = _monitoringService.Stats.RequestsPerMinute;

            if (data.Count == 0) return;

            double canvasWidth = ChartCanvas.ActualWidth > 0 ? ChartCanvas.ActualWidth : 400;
            double canvasHeight = ChartCanvas.ActualHeight > 0 ? ChartCanvas.ActualHeight : 100;
            double maxValue = data.Values.Max();

            var sortedData = data.OrderBy(d => d.Key).TakeLast(10).ToList();
            double barWidth = canvasWidth / Math.Max(sortedData.Count, 1);

            int i = 0;
            foreach (var kvp in sortedData)
            {
                double barHeight = maxValue > 0 ? (kvp.Value / maxValue) * canvasHeight : 0;
                var rect = new Rectangle
                {
                    Width = Math.Max(barWidth - 2, 2),
                    Height = Math.Max(barHeight, 1),
                    Fill = Brushes.SteelBlue,
                    Stroke = Brushes.DarkBlue,
                    StrokeThickness = 0.5
                };
                Canvas.SetLeft(rect, i * barWidth);
                Canvas.SetTop(rect, canvasHeight - barHeight);
                ChartCanvas.Children.Add(rect);
                i++;
            }
        }
        private void FilterLogs(object sender, SelectionChangedEventArgs e)
        {
            if (!_isInitialized) return;
            RefreshFilteredLogs();
        }
        private void RefreshFilteredLogs()
        {
            if (_monitoringService == null) return;

            string? method = (CmbMethodFilter.SelectedItem as ComboBoxItem)?.Content?.ToString();
            var filtered = _monitoringService.FilterLogs(method == "Все" ? null : method, null);

            TxtServerLogs.Clear();
            foreach (var log in filtered.Take(200))
            {
                TxtServerLogs.AppendText(log.ToString() + Environment.NewLine);
            }
        }

        private void SaveLogs_Click(object sender, RoutedEventArgs e)
        {
            _monitoringService?.SaveLogsToFile();
            MessageBox.Show("Логи сохранены в logs.txt", "Сохранение", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        private async void SendRequest_Click(object sender, RoutedEventArgs e)
        {
            if (_clientService == null || _monitoringService == null) return;

            string url = TxtUrl.Text.Trim();
            string method = ((ComboBoxItem)CmbMethod.SelectedItem).Content.ToString() ?? "GET";
            string body = TxtRequestBody.Text.Trim();

            if (string.IsNullOrEmpty(url))
            {
                MessageBox.Show("Введите URL.", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            try
            {
                string response;
                if (method == "GET")
                {
                    response = await _clientService.SendGetRequest(url);
                }
                else
                {
                    response = await _clientService.SendPostRequest(url, body);
                }

                TxtResponse.Text = response;
                _monitoringService.LogResponse(method, url, 200, body);
            }
            catch (Exception ex)
            {
                TxtResponse.Text = $"Ошибка: {ex.Message}";
            }
        }
    }
}