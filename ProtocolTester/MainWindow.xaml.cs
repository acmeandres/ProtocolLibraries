using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;

using System.IO;
using System.Threading;
using Newtonsoft.Json;

// Import Aura Library Services & Models
using Axl.Base.Icmp.Services;
using Axl.Base.Wmi.Services;
using Axl.Base.Models;
using Axl.Base.Interfaces;
using Axl.Base.Snmp.Services;
using Axl.Base.Ilo.Domain;
using IloRequestBuilder = Axl.Base.Ilo.Domain.Models.IloRequestBuilder;
using Axl.Base.Ilo.Infrastructure.Adapters;
using Axl.Base.IloSnmp.Infrastructure.Adapters;
using Axl.Base.IloSnmp.Infrastructure.Profiles;
using Axl.Base.OpcDa.Services;
using Axl.Base.OpcUa;
using Axl.Base.Common.Builders;
using Axl.Base.Common.Factories;
using Axl.Base.MqttNet.Services;
using Axl.Base.Historian.WW.Services;
using Axl.Base.Epo.Data;
using Axl.Base.Epo.Repositories;
using Axl.Base.Http.Models;
using Axl.Base.Http.Services;
using MQTTnet.Protocol;

namespace ProtocolTester
{
    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    public partial class MainWindow : Window
    {
        private readonly IcmpService _icmpService;
        private readonly WmiService _wmiService;
        private readonly SnmpService _snmpService;
        private readonly IloRedfishAdapter _iloRedfishAdapter;
        private readonly IloSnmpAdapter _iloSnmpAdapter;
        private readonly OpcDaService _opcDaService;

        private CancellationTokenSource _cts;
        private bool _isExecuting = false;

        public MainWindow()
        {
            InitializeComponent();

            var version = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version;
            string verStr = $"{version.Major}.{version.Minor}.{version.Build}";
            Title = $"Aura - Protocol Diagnostics & Acquisition Tester v{verStr}";

            _icmpService = new IcmpService();
            _wmiService = new WmiService();
            _snmpService = new SnmpService();
            _iloRedfishAdapter = new IloRedfishAdapter();
            _iloSnmpAdapter = new IloSnmpAdapter();
            IloServiceFactory.RegisterSnmpAdapter(() => new IloSnmpAdapter());
            _opcDaService = new OpcDaService();

            LogMessage($"Aura Protocol Diagnostics Suite v{verStr} initialized successfully.");
            LogMessage("Ready to execute acquisition tests across ICMP, WMI, SNMPv1/v2c/v3, iLO SNMP, Redfish API, OPC UA, OPC DA, and REST API.");

            LoadConfiguration();
        }

        #region Helper Logging & UI Methods

        private readonly List<string> _rawLogs = new List<string>();

        private void LogMessage(string message)
        {
            Dispatcher.Invoke(() =>
            {
                var timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff");
                var line = $"[{timestamp}] {message}";
                _rawLogs.Add(line);

                var filter = TxtFilterConsole?.Text?.Trim();
                if (string.IsNullOrEmpty(filter) || line.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    TxtConsoleOutput.AppendText(line + "\r\n");
                    TxtConsoleOutput.ScrollToEnd();
                }
            });
        }

        private void SetStatus(string text, bool isBusy = false)
        {
            Dispatcher.Invoke(() =>
            {
                TxtStatusBadge.Text = isBusy ? $"⏳ {text}" : $"● {text}";
                TxtStatusBadge.Foreground = isBusy
                    ? (SolidColorBrush)FindResource("WarningOrangeBrush")
                    : (SolidColorBrush)FindResource("AuraEmeraldBrush");
            });
        }

        private void SetButtonsEnabled(bool isEnabled)
        {
            Dispatcher.Invoke(() =>
            {
                _isExecuting = !isEnabled;
                if (BtnStopExecution != null) BtnStopExecution.IsEnabled = !isEnabled;

                BtnRunIcmp.IsEnabled = isEnabled;
                BtnRunWmi.IsEnabled = isEnabled;
                BtnRunSnmp.IsEnabled = isEnabled;
                BtnRunIloRedfish.IsEnabled = isEnabled;
                BtnRunIloSnmp.IsEnabled = isEnabled;
                BtnRunOpcUa.IsEnabled = isEnabled;
                BtnBrowseOpcUa.IsEnabled = isEnabled;
                BtnRunOpcDa.IsEnabled = isEnabled;
                BtnRunRest.IsEnabled = isEnabled;
                if (BtnRunMqtt != null) BtnRunMqtt.IsEnabled = isEnabled;
                if (BtnRunHistorian != null) BtnRunHistorian.IsEnabled = isEnabled;
            });
        }

        private void BtnClearLog_Click(object sender, RoutedEventArgs e)
        {
            _rawLogs.Clear();
            TxtConsoleOutput.Clear();
            TxtExecutionTime.Text = string.Empty;
        }

        private void BtnCopyLog_Click(object sender, RoutedEventArgs e)
        {
            if (!string.IsNullOrEmpty(TxtConsoleOutput.Text))
            {
                Clipboard.SetText(TxtConsoleOutput.Text);
                MessageBox.Show("Console output copied to clipboard.", "Information", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        private void TxtFilterConsole_TextChanged(object sender, TextChangedEventArgs e)
        {
            var filter = TxtFilterConsole.Text?.Trim();
            if (string.IsNullOrEmpty(filter))
            {
                TxtConsoleOutput.Text = string.Join("\r\n", _rawLogs) + (_rawLogs.Count > 0 ? "\r\n" : "");
            }
            else
            {
                var filtered = _rawLogs.Where(l => l.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0);
                TxtConsoleOutput.Text = string.Join("\r\n", filtered) + "\r\n";
            }
            TxtConsoleOutput.ScrollToEnd();
        }

        private void BtnExportLog_Click(object sender, RoutedEventArgs e)
        {
            if (_rawLogs.Count == 0)
            {
                MessageBox.Show("No logs to export.", "Information", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            try
            {
                var sfd = new Microsoft.Win32.SaveFileDialog
                {
                    Filter = "Log File (*.log)|*.log|Text File (*.txt)|*.txt|All Files (*.*)|*.*",
                    FileName = $"Aura_Protocol_Log_{DateTime.Now:yyyyMMdd_HHmmss}.log"
                };

                if (sfd.ShowDialog() == true)
                {
                    System.IO.File.WriteAllLines(sfd.FileName, _rawLogs);
                    MessageBox.Show($"Log exported successfully to:\n{sfd.FileName}", "Export Completed", MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to export log: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnStopExecution_Click(object sender, RoutedEventArgs e)
        {
            if (_cts != null && !_cts.IsCancellationRequested)
            {
                _cts.Cancel();
                LogMessage("[ABORT] Cancellation requested by user. Terminating operation/loop...");
                SetStatus("Stopping...", true);
                if (BtnStopExecution != null) BtnStopExecution.IsEnabled = false;
            }
        }

        private void BtnTogglePassword_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is string tag)
            {
                switch (tag)
                {
                    case "Wmi":
                        TogglePasswordVisibility(TxtWmiPassword, TxtWmiPasswordVisible);
                        break;
                    case "SnmpAuth":
                        TogglePasswordVisibility(TxtSnmpAuthPass, TxtSnmpAuthPassVisible);
                        break;
                    case "SnmpPriv":
                        TogglePasswordVisibility(TxtSnmpPrivPass, TxtSnmpPrivPassVisible);
                        break;
                    case "IloRedfish":
                        TogglePasswordVisibility(TxtIloRedfishPassword, TxtIloRedfishPasswordVisible);
                        break;
                    case "IloSnmpAuth":
                        TogglePasswordVisibility(TxtIloSnmpAuthPass, TxtIloSnmpAuthPassVisible);
                        break;
                    case "IloSnmpPriv":
                        TogglePasswordVisibility(TxtIloSnmpPrivPass, TxtIloSnmpPrivPassVisible);
                        break;
                    case "OpcUa":
                        TogglePasswordVisibility(TxtOpcUaPassword, TxtOpcUaPasswordVisible);
                        break;
                    case "Mqtt":
                        TogglePasswordVisibility(TxtMqttPassword, TxtMqttPasswordVisible);
                        break;
                    case "Historian":
                        TogglePasswordVisibility(TxtHistorianPassword, TxtHistorianPasswordVisible);
                        break;
                    case "Epo":
                        TogglePasswordVisibility(TxtEpoPassword, TxtEpoPasswordVisible);
                        break;
                }
            }
        }

        private void TogglePasswordVisibility(PasswordBox pBox, TextBox tBox)
        {
            if (pBox.Visibility == Visibility.Visible)
            {
                tBox.Text = pBox.Password;
                pBox.Visibility = Visibility.Collapsed;
                tBox.Visibility = Visibility.Visible;
                tBox.Focus();
                tBox.CaretIndex = tBox.Text.Length;
            }
            else
            {
                pBox.Password = tBox.Text;
                tBox.Visibility = Visibility.Collapsed;
                pBox.Visibility = Visibility.Visible;
                pBox.Focus();
            }
        }

        private string GetPassword(PasswordBox pBox, TextBox tBox)
        {
            return pBox.Visibility == Visibility.Visible ? pBox.Password : tBox.Text;
        }

        private void SetPassword(PasswordBox pBox, TextBox tBox, string val)
        {
            var cleanVal = val ?? string.Empty;
            pBox.Password = cleanVal;
            tBox.Text = cleanVal;
        }

        private async Task ExecuteWithLoopAsync(Func<CancellationToken, Task> testAction)
        {
            _cts = new CancellationTokenSource();
            var token = _cts.Token;

            SetButtonsEnabled(false);

            bool isLoop = ChkContinuousPolling.IsChecked == true;
            if (!int.TryParse(TxtPollingInterval.Text.Trim(), out var intervalSec) || intervalSec < 1)
            {
                intervalSec = 5;
            }

            int iteration = 1;
            try
            {
                do
                {
                    if (isLoop)
                    {
                        LogMessage($"\r\n--- [MONITOR ITERATION #{iteration++}] {DateTime.Now:yyyy-MM-dd HH:mm:ss} ---");
                    }

                    await testAction(token);

                    if (token.IsCancellationRequested) break;

                    if (isLoop)
                    {
                        LogMessage($"[MONITOR] Next acquisition cycle in {intervalSec} second(s)...");
                        await Task.Delay(TimeSpan.FromSeconds(intervalSec), token);
                    }
                } while (isLoop && !token.IsCancellationRequested);
            }
            catch (OperationCanceledException)
            {
                LogMessage("[STOP] Execution successfully stopped.");
            }
            catch (Exception ex)
            {
                LogMessage($"[LOOP EXCEPTION] {ex.Message}");
            }
            finally
            {
                SetStatus("Ready for testing", false);
                SetButtonsEnabled(true);
                _cts?.Dispose();
                _cts = null;
            }
        }

        #endregion

        #region ICMP Ping

        private async void BtnRunIcmp_Click(object sender, RoutedEventArgs e)
        {
            var deviceId = TxtIcmpDeviceId.Text.Trim();
            var targetIp = TxtIcmpIp.Text.Trim();

            if (!int.TryParse(TxtIcmpTimeout.Text.Trim(), out var timeoutMs))
            {
                timeoutMs = 2000;
            }

            if (!int.TryParse(TxtIcmpAttempts.Text.Trim(), out var attempts))
            {
                attempts = 3;
            }

            SetStatus("Executing ICMP Ping...", true);

            await ExecuteWithLoopAsync(async (token) =>
            {
                var stopwatch = Stopwatch.StartNew();
                LogMessage("=================================================================");
                LogMessage($"[ICMP] Starting Ping test to: {targetIp} ({deviceId})");
                LogMessage($"[ICMP] Attempts: {attempts}, Timeout: {timeoutMs} ms");

                await Task.Run(() =>
                {
                    try
                    {
                        if (token.IsCancellationRequested) return;

                        string errorMessage = string.Empty;
                        var pingResult = _icmpService.Read(deviceId, targetIp, out errorMessage, timeoutMs, attempts);

                        if (pingResult != null)
                        {
                            LogMessage($"[ICMP] [OK] Reply received from {pingResult.IP}");
                            LogMessage($"[ICMP] Status: {pingResult.Status}");
                            LogMessage($"[ICMP] Absent: {pingResult.Absent}");
                            LogMessage($"[ICMP] Successful Packets: {pingResult.SuccessCount}/{attempts}");
                            LogMessage($"[ICMP] Packet Loss: {pingResult.LossRate:0.##}%");
                            LogMessage($"[ICMP] Average Round Trip (TOF): {pingResult.AverageTOF} ms");
                            if (pingResult.LastSeen.HasValue)
                            {
                                LogMessage($"[ICMP] Last Seen: {pingResult.LastSeen.Value:yyyy-MM-dd HH:mm:ss}");
                            }
                        }
                        else
                        {
                            LogMessage("[ICMP] [ERROR] No response received or failed to process.");
                            if (!string.IsNullOrEmpty(errorMessage))
                            {
                                LogMessage($"[ICMP] Error Detail: {errorMessage}");
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        LogMessage($"[ICMP] [EXCEPTION] {ex.Message}");
                    }
                });

                stopwatch.Stop();
                TxtExecutionTime.Text = $"Duration: {stopwatch.ElapsedMilliseconds} ms";
            });
        }

        #endregion

        #region WMI Diagnostics

        private void CmbWmiPreset_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (TxtWmiQuery == null) return;

            switch (CmbWmiPreset.SelectedIndex)
            {
                case 0:
                    TxtWmiQuery.Text = "SELECT Caption, Version, FreePhysicalMemory, TotalVisibleMemorySize FROM Win32_OperatingSystem";
                    break;
                case 1:
                    TxtWmiQuery.Text = "SELECT Name, NumberOfCores, NumberOfLogicalProcessors, MaxClockSpeed, LoadPercentage FROM Win32_Processor";
                    break;
                case 2:
                    TxtWmiQuery.Text = "SELECT DeviceID, VolumeName, Size, FreeSpace, FileSystem FROM Win32_LogicalDisk WHERE DriveType = 3";
                    break;
                case 3:
                    TxtWmiQuery.Text = "SELECT Manufacturer, Capacity, Speed, MemoryType, DeviceLocator FROM Win32_PhysicalMemory";
                    break;
                case 4:
                    TxtWmiQuery.Text = "SELECT Name, DisplayName, State, StartMode, Status FROM Win32_Service WHERE State = 'Running'";
                    break;
            }
        }

        private async void BtnRunWmi_Click(object sender, RoutedEventArgs e)
        {
            var targetIp = TxtWmiIp.Text.Trim();
            var username = TxtWmiUser.Text.Trim();
            var password = GetPassword(TxtWmiPassword, TxtWmiPasswordVisible);
            var wmiNamespace = TxtWmiNamespace.Text.Trim();
            var query = TxtWmiQuery.Text.Trim();

            if (!int.TryParse(TxtWmiPort.Text.Trim(), out var port))
            {
                port = 0;
            }

            if (string.IsNullOrEmpty(targetIp))
            {
                MessageBox.Show("Please specify the target IP or hostname.", "Validation", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            SetStatus("Executing WMI Query...", true);

            await ExecuteWithLoopAsync(async (token) =>
            {
                var stopwatch = Stopwatch.StartNew();
                LogMessage("=================================================================");
                LogMessage($"[WMI] Querying Namespace '{wmiNamespace}' on {targetIp}:{(port == 0 ? "Default/Local" : port.ToString())}");
                LogMessage($"[WMI] User: {(string.IsNullOrEmpty(username) ? "(Local Credentials)" : username)}");
                LogMessage($"[WMI] Input Query: {query}");

                await Task.Run(() =>
                {
                    try
                    {
                        if (token.IsCancellationRequested) return;

                        var request = WmiRequestBuilder.Create()
                            .WithDevice("wmi_test_device")
                            .WithTarget(targetIp, port)
                            .WithCredentials(username, password)
                            .WithNamespace(wmiNamespace)
                            .WithRawQuery(query)
                            .WithTimeout(15)
                            .Build();

                        string errorMessage = string.Empty;
                        List<Dictionary<string, string>> results = null;

                        var execResult = _wmiService.ExecuteAsync(request, token).GetAwaiter().GetResult();
                        if (execResult != null && execResult.IsSuccess && execResult.Value != null)
                        {
                            results = execResult.Value;
                        }
                        else
                        {
                            errorMessage = execResult?.Error ?? "Unknown execution failure.";
                        }

                        if (results != null && results.Count > 0)
                        {
                            LogMessage($"[WMI] [OK] Query returned {results.Count} record(s):");
                            int index = 1;
                            foreach (var row in results)
                            {
                                LogMessage($"  --- Record #{index++} ---");
                                if (row != null)
                                {
                                    foreach (var kvp in row)
                                    {
                                        LogMessage($"    {kvp.Key} = {kvp.Value}");
                                    }
                                }
                            }
                        }
                        else
                        {
                            LogMessage("[WMI] [WARNING/ERROR] Query returned 0 records.");
                            if (!string.IsNullOrEmpty(errorMessage))
                            {
                                LogMessage($"[WMI] Error Detail: {errorMessage}");
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        LogMessage($"[WMI] [EXCEPTION] {ex.Message}");
                    }
                });

                stopwatch.Stop();
                TxtExecutionTime.Text = $"Duration: {stopwatch.ElapsedMilliseconds} ms";
            });
        }

        #endregion

        #region SNMP v1 / v2c / v3

        private void CmbSnmpVersion_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (GridSnmpV1V2 == null || GridSnmpV3 == null) return;

            if (CmbSnmpVersion.SelectedIndex == 2) // v3
            {
                GridSnmpV1V2.Visibility = Visibility.Collapsed;
                GridSnmpV3.Visibility = Visibility.Visible;
            }
            else // v1 or v2c
            {
                GridSnmpV1V2.Visibility = Visibility.Visible;
                GridSnmpV3.Visibility = Visibility.Collapsed;
            }
        }

        private async void BtnRunSnmp_Click(object sender, RoutedEventArgs e)
        {
            var deviceId = TxtSnmpDeviceId.Text.Trim();
            var targetIp = TxtSnmpIp.Text.Trim();

            if (!int.TryParse(TxtSnmpPort.Text.Trim(), out var port)) port = 161;
            if (!int.TryParse(TxtSnmpTimeout.Text.Trim(), out var timeoutMs)) timeoutMs = 3000;

            int version = 3;
            if (CmbSnmpVersion.SelectedIndex == 0) version = 1;
            else if (CmbSnmpVersion.SelectedIndex == 1) version = 2;

            var operation = CmbSnmpOperation.SelectedIndex; // 0 = GET, 1 = WALK
            var oidsRaw = TxtSnmpOids.Text;

            var community = TxtSnmpCommunity.Text.Trim();
            var username = TxtSnmpUser.Text.Trim();
            var authPass = GetPassword(TxtSnmpAuthPass, TxtSnmpAuthPassVisible);
            var privPass = GetPassword(TxtSnmpPrivPass, TxtSnmpPrivPassVisible);
            var authProto = (CmbSnmpAuthProto.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "SHA1";
            var privProto = (CmbSnmpPrivProto.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "AES128";
            var context = TxtSnmpContext.Text.Trim();

            SetStatus($"Executing SNMP v{version}...", true);

            await ExecuteWithLoopAsync(async (token) =>
            {
                var stopwatch = Stopwatch.StartNew();
                LogMessage("=================================================================");
                LogMessage($"[SNMP] Querying {targetIp}:{port} (Version: {version}, Operation: {(operation == 0 ? "GET" : "WALK")})");
                if (version == 3)
                {
                    LogMessage($"[SNMP] User: {username}, Auth: {authProto}, Priv: {privProto}, Context: '{context}'");
                }
                else
                {
                    LogMessage($"[SNMP] Community: {community}");
                }

                await Task.Run(() =>
                {
                    try
                    {
                        if (token.IsCancellationRequested) return;

                        string errorMessage = string.Empty;
                        Dictionary<string, string> results = null;

                        var builder = SnmpRequestBuilder.Create()
                            .WithDevice(deviceId)
                            .WithTarget(targetIp, port)
                            .WithTimeout(timeoutMs);

                        if (version == 1)
                        {
                            builder.WithVersion1(community);
                        }
                        else if (version == 2)
                        {
                            builder.WithVersion2c(community);
                        }
                        else
                        {
                            builder.WithVersion3(username, authPass, privPass, authProto, privProto, context);
                        }

                        if (operation == 0) // GET
                        {
                            var oidList = oidsRaw.Split(new[] { ',', ';', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                                                 .Select(o => o.Trim())
                                                 .Where(o => !string.IsNullOrEmpty(o))
                                                 .ToList();
                            builder.ForGet(oidList);
                        }
                        else // WALK
                        {
                            var rootOid = oidsRaw.Split(new[] { ',', ';', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()?.Trim() ?? "1.3.6.1.2.1.1";
                            builder.ForWalk(rootOid);
                        }

                        var request = builder.Build();
                        var execResult = _snmpService.ExecuteAsync(request, token).GetAwaiter().GetResult();

                        if (execResult != null && execResult.IsSuccess && execResult.Value != null)
                        {
                            results = execResult.Value;
                        }
                        else
                        {
                            errorMessage = execResult?.Error ?? "Unknown execution failure.";
                        }

                        if (results != null && results.Count > 0)
                        {
                            LogMessage($"[SNMP] [OK] Query succeeded. Retrieved {results.Count} OID(s):");
                            foreach (var kvp in results)
                            {
                                LogMessage($"  OID: {kvp.Key} => {kvp.Value}");
                            }
                        }
                        else
                        {
                            LogMessage("[SNMP] [ERROR] No results received from device.");
                            if (!string.IsNullOrEmpty(errorMessage))
                            {
                                LogMessage($"[SNMP] Detail: {errorMessage}");
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        LogMessage($"[SNMP] [EXCEPTION] {ex.Message}");
                    }
                });

                stopwatch.Stop();
                TxtExecutionTime.Text = $"Duration: {stopwatch.ElapsedMilliseconds} ms";
            });
        }

        #endregion

        #region iLO by Redfish

        private async void BtnRunIloRedfish_Click(object sender, RoutedEventArgs e)
        {
            var targetIp = TxtIloRedfishIp.Text.Trim();
            var username = TxtIloRedfishUser.Text.Trim();
            var password = GetPassword(TxtIloRedfishPassword, TxtIloRedfishPasswordVisible);

            if (string.IsNullOrEmpty(targetIp))
            {
                MessageBox.Show("Please specify the iLO IP address.", "Validation", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            SetStatus("Querying iLO via Redfish...", true);

            await ExecuteWithLoopAsync(async (token) =>
            {
                var stopwatch = Stopwatch.StartNew();
                LogMessage("=================================================================");
                LogMessage($"[iLO Redfish] Querying HTTPS REST API at {targetIp} with user '{username}'");

                await Task.Run(() =>
                {
                    try
                    {
                        if (token.IsCancellationRequested) return;

                        var config = IloRequestBuilder.Create()
                            .WithTarget(targetIp)
                            .ViaRedfish(username, password)
                            .WithTimeout(8000)
                            .Build();

                        IloMetrics metrics = IloServiceFactory.Execute(config);

                        if (metrics != null)
                        {
                            PrintIloMetrics("[iLO Redfish]", metrics);
                        }
                        else
                        {
                            LogMessage("[iLO Redfish] [ERROR] Failed to retrieve metrics from Redfish endpoint.");
                        }
                    }
                    catch (Exception ex)
                    {
                        LogMessage($"[iLO Redfish] [EXCEPTION] {ex.Message}");
                    }
                });

                stopwatch.Stop();
                TxtExecutionTime.Text = $"Duration: {stopwatch.ElapsedMilliseconds} ms";
            });
        }

        #endregion

        #region iLO by SNMP

        private async void BtnRunIloSnmp_Click(object sender, RoutedEventArgs e)
        {
            var deviceId = TxtIloSnmpDeviceId.Text.Trim();
            var targetIp = TxtIloSnmpIp.Text.Trim();

            if (!int.TryParse(TxtIloSnmpPort.Text.Trim(), out var port)) port = 161;
            if (!int.TryParse(TxtIloSnmpTimeout.Text.Trim(), out var timeoutMs)) timeoutMs = 3000;

            int version = 3;
            if (CmbIloSnmpVersion.SelectedIndex == 0) version = 1;
            else if (CmbIloSnmpVersion.SelectedIndex == 1) version = 2;

            var username = TxtIloSnmpUser.Text.Trim();
            var authPass = GetPassword(TxtIloSnmpAuthPass, TxtIloSnmpAuthPassVisible);
            var privPass = GetPassword(TxtIloSnmpPrivPass, TxtIloSnmpPrivPassVisible);
            var community = TxtIloSnmpCommunity.Text.Trim();
            var context = TxtIloSnmpContext.Text.Trim();
            var authProto = (CmbIloSnmpAuthProto.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "SHA1";
            var privProto = (CmbIloSnmpPrivProto.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "AES128";

            SetStatus("Querying iLO SNMP Metrics...", true);

            await ExecuteWithLoopAsync(async (token) =>
            {
                var stopwatch = Stopwatch.StartNew();
                LogMessage("=================================================================");
                LogMessage($"[iLO SNMP] Querying iLO server at {targetIp}:{port} (SNMP v{version})");

                await Task.Run(() =>
                {
                    try
                    {
                        if (token.IsCancellationRequested) return;

                        var effectiveComm = version == 3 ? context : community;

                        // Step 1: Query sysDescr (.1.3.6.1.2.1.1.1.0) and sysObjectID (.1.3.6.1.2.1.1.2.0)
                        // to verify SNMP connectivity and determine device/BMC brand before attempting full metrics collection.
                        LogMessage($"[iLO SNMP] Probing target system identity and vendor brand at {targetIp}...");

                        var probeOids = new List<string> { "1.3.6.1.2.1.1.1.0", "1.3.6.1.2.1.1.2.0" };
                        string probeError = string.Empty;

                        var probeResults = _snmpService.Get(
                            deviceId,
                            targetIp,
                            port,
                            version,
                            probeOids,
                            out probeError,
                            effectiveComm,
                            username,
                            authPass,
                            privPass,
                            timeoutMs,
                            false,
                            authProto,
                            privProto
                        );

                        if (probeResults == null || probeResults.Count == 0)
                        {
                            LogMessage($"[iLO SNMP] [CONNECTION ERROR] No SNMP response received from {targetIp}:{port}.");
                            if (!string.IsNullOrEmpty(probeError))
                            {
                                LogMessage($"[iLO SNMP] Error Detail: {probeError}");
                            }
                            LogMessage("[iLO SNMP] Aborting metrics acquisition because the target device is unreachable or SNMP credentials are invalid.");
                            return;
                        }

                        // Extract sysDescr and sysObjectID
                        probeResults.TryGetValue("1.3.6.1.2.1.1.1.0", out var sysDescr);
                        probeResults.TryGetValue("1.3.6.1.2.1.1.2.0", out var sysObjectId);

                        sysDescr = sysDescr ?? string.Empty;
                        sysObjectId = sysObjectId ?? string.Empty;

                        LogMessage($"[iLO SNMP] [IDENTITY DETECTED]");
                        LogMessage($"[iLO SNMP]   sysDescr    : {(string.IsNullOrEmpty(sysDescr) ? "(empty)" : sysDescr)}");
                        LogMessage($"[iLO SNMP]   sysObjectID : {(string.IsNullOrEmpty(sysObjectId) ? "(empty)" : sysObjectId)}");

                        // Resolve vendor profile from BmcProfileRegistry
                        var profileRegistry = new BmcProfileRegistry();
                        var resolvedProfile = profileRegistry.ResolveProfile(sysObjectId, sysDescr);
                        var vendorName = resolvedProfile?.VendorName ?? "Unknown";

                        LogMessage($"[iLO SNMP]   Identified Hardware Brand: {vendorName} ({resolvedProfile?.GetType().Name ?? "None"})");

                        if (resolvedProfile is GenericBmcProfile || vendorName.Equals("Generic", StringComparison.OrdinalIgnoreCase))
                        {
                            LogMessage("[iLO SNMP] [WARNING] The target device was reached, but its sysObjectID/sysDescr does not match supported BMC profiles (HPE iLO, Dell iDRAC, Lenovo XCC). Metrics may be partially or completely unknown.");
                        }
                        else
                        {
                            LogMessage($"[iLO SNMP] [OK] Supported server brand detected: {vendorName}. Proceeding with telemetry acquisition...");
                        }

                        // Step 2: Query full BMC metrics using Builder + Factory
                        var builder = IloRequestBuilder.Create()
                            .WithDevice(deviceId)
                            .WithTarget(targetIp, port)
                            .WithTimeout(timeoutMs);

                        if (version == 1)
                        {
                            builder.ViaSnmpV1(community, port);
                        }
                        else if (version == 2)
                        {
                            builder.ViaSnmpV2c(community, port);
                        }
                        else
                        {
                            builder.ViaSnmpV3(username, authPass, privPass, authProto, privProto, context, port);
                        }

                        var iloConfig = builder.Build();
                        IloMetrics metrics = IloServiceFactory.Execute(iloConfig);

                        if (metrics != null)
                        {
                            PrintIloMetrics("[iLO SNMP]", metrics);
                        }
                        else
                        {
                            LogMessage("[iLO SNMP] [ERROR] Failed to retrieve server metrics via SNMP.");
                        }
                    }
                    catch (Exception ex)
                    {
                        LogMessage($"[iLO SNMP] [EXCEPTION] {ex.Message}");
                    }
                });

                stopwatch.Stop();
                TxtExecutionTime.Text = $"Duration: {stopwatch.ElapsedMilliseconds} ms";
            });
        }

        private void PrintIloMetrics(string prefix, IloMetrics metrics)
        {
            LogMessage($"{prefix} [OK] Hardware metrics acquired successfully:");
            LogMessage($"{prefix}   Server IP             : {metrics.ServerIp}");
            if (metrics.RawDetails != null && metrics.RawDetails.TryGetValue("ServerModel", out var modelObj) && modelObj != null)
            {
                LogMessage($"{prefix}   Server Model          : {modelObj}");
            }
            LogMessage($"{prefix}   System Health Rollup  : {metrics.SystemHealthRollup}");
            LogMessage($"{prefix}   Power State           : {metrics.PowerState} ({metrics.PowerWatts} W)");
            if (metrics.Psu1Watts.HasValue || metrics.Psu2Watts.HasValue)
            {
                LogMessage($"{prefix}   Power Supplies        : PSU1 = {metrics.Psu1Watts} W, PSU2 = {metrics.Psu2Watts} W");
            }
            LogMessage($"{prefix}   Memory / DIMM Health  : {metrics.DimmHealth}");
            LogMessage($"{prefix}   Storage Health        : {metrics.StorageHealth}");
            LogMessage($"{prefix}   Firmware Version      : {metrics.FirmwareVersion}");
            LogMessage($"{prefix}   Inlet Temperature     : {metrics.InletTempC} °C");
            LogMessage($"{prefix}   CPU 1 Temperature     : {metrics.Cpu1TempC} °C");
            LogMessage($"{prefix}   CPU 2 Temperature     : {metrics.Cpu2TempC} °C");
            LogMessage($"{prefix}   Average Fan Speed     : {metrics.FanAvgPct} %");

            if (metrics.Processors != null && metrics.Processors.Count > 0)
            {
                LogMessage($"{prefix}   Processors:");
                foreach (var cpu in metrics.Processors)
                {
                    LogMessage($"{prefix}     - {cpu}");
                }
            }

            if (metrics.NetworkInterfaces != null && metrics.NetworkInterfaces.Count > 0)
            {
                LogMessage($"{prefix}   Network Interfaces:");
                foreach (var nic in metrics.NetworkInterfaces)
                {
                    LogMessage($"{prefix}     - {nic}");
                }
            }
        }

        #endregion

        #region OPC UA

        private async void BtnRunOpcUa_Click(object sender, RoutedEventArgs e)
        {
            var endpointUrl = TxtOpcUaEndpoint.Text.Trim();
            var username = TxtOpcUaUser.Text.Trim();
            var password = GetPassword(TxtOpcUaPassword, TxtOpcUaPasswordVisible);

            if (!int.TryParse(TxtOpcUaTimeout.Text.Trim(), out var timeoutMs)) timeoutMs = 5000;

            var nodesRaw = TxtOpcUaNodes.Text;
            var nodeIds = nodesRaw.Split(new[] { ',', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                                  .Select(n => n.Trim())
                                  .Where(n => !string.IsNullOrEmpty(n))
                                  .ToList();

            if (string.IsNullOrEmpty(endpointUrl))
            {
                MessageBox.Show("Please specify the OPC UA Endpoint URL.", "Validation", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            SetStatus("Connecting & Reading OPC UA...", true);

            await ExecuteWithLoopAsync(async (token) =>
            {
                var stopwatch = Stopwatch.StartNew();
                LogMessage("=================================================================");
                LogMessage($"[OPC UA] Connecting to Endpoint: {endpointUrl}");
                LogMessage($"[OPC UA] Node IDs configured ({nodeIds.Count}): {string.Join(" | ", nodeIds)}");

                await Task.Run(async () =>
                {
                    OpcUaClient client = null;
                    try
                    {
                        if (token.IsCancellationRequested) return;

                        client = new OpcUaClient(endpointUrl, timeoutMs, username, password);
                        await client.ConnectAsync(token);
                        LogMessage("[OPC UA] [CONNECTED] OPC UA Session established.");

                        var readResult = await client.ReadNodesAsync(nodeIds, token);
                        if (readResult != null && readResult.IsSuccess && readResult.Value != null)
                        {
                            LogMessage($"[OPC UA] [OK] Successfully read {readResult.Value.Count} node(s):");
                            foreach (var kvp in readResult.Value)
                            {
                                LogMessage($"  NodeId: {kvp.Key} => Value: {kvp.Value}");
                            }
                        }
                        else
                        {
                            LogMessage("[OPC UA] [ERROR] Failed to read nodes.");
                            if (readResult != null)
                            {
                                LogMessage($"[OPC UA] Error: {readResult.Error}");
                                if (readResult.Errors != null)
                                {
                                    foreach (var err in readResult.Errors)
                                    {
                                        LogMessage($"[OPC UA] Detail: {err}");
                                    }
                                }
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        LogMessage($"[OPC UA] [EXCEPTION] {ex.Message}");
                    }
                    finally
                    {
                        client?.Dispose();
                    }
                });

                stopwatch.Stop();
                TxtExecutionTime.Text = $"Duration: {stopwatch.ElapsedMilliseconds} ms";
            });
        }

        private async void BtnBrowseOpcUa_Click(object sender, RoutedEventArgs e)
        {
            var endpointUrl = TxtOpcUaEndpoint.Text.Trim();
            var username = TxtOpcUaUser.Text.Trim();
            var password = GetPassword(TxtOpcUaPassword, TxtOpcUaPasswordVisible);

            if (!int.TryParse(TxtOpcUaTimeout.Text.Trim(), out var timeoutMs)) timeoutMs = 5000;

            SetButtonsEnabled(false);
            SetStatus("Browsing OPC UA Tree...", true);
            var stopwatch = Stopwatch.StartNew();

            LogMessage("=================================================================");
            LogMessage($"[OPC UA Browse] Browsing Objects Root at: {endpointUrl}");

            await Task.Run(async () =>
            {
                OpcUaClient client = null;
                try
                {
                    client = new OpcUaClient(endpointUrl, timeoutMs, username, password);
                    await client.ConnectAsync();
                    LogMessage("[OPC UA] Connected. Browsing child nodes...");

                    var browseResult = await client.BrowseNodesAsync("i=84"); // ObjectsFolder
                    if (browseResult != null && browseResult.IsSuccess && browseResult.Value != null)
                    {
                        LogMessage($"[OPC UA Browse] [OK] Discovered {browseResult.Value.Count} child node(s):");
                        foreach (var kvp in browseResult.Value)
                        {
                            LogMessage($"  Node: {kvp.Key} ({kvp.Value})");
                        }
                    }
                    else
                    {
                        LogMessage("[OPC UA Browse] [WARNING] No nodes returned or browse failed.");
                        if (browseResult != null && !string.IsNullOrEmpty(browseResult.Error))
                        {
                            LogMessage($"[OPC UA Browse] Error: {browseResult.Error}");
                        }
                    }
                }
                catch (Exception ex)
                {
                    LogMessage($"[OPC UA Browse] [EXCEPTION] {ex.Message}");
                }
                finally
                {
                    client?.Dispose();
                }
            });

            stopwatch.Stop();
            TxtExecutionTime.Text = $"Duration: {stopwatch.ElapsedMilliseconds} ms";
            SetStatus("Ready for testing", false);
            SetButtonsEnabled(true);
        }

        #endregion

        #region OPC DA

        private async void BtnRunOpcDa_Click(object sender, RoutedEventArgs e)
        {
            var deviceId = TxtOpcDaDeviceId.Text.Trim();
            var targetIp = TxtOpcDaIp.Text.Trim();
            var serverProgId = TxtOpcDaServerName.Text.Trim();

            if (!int.TryParse(TxtOpcDaRetry.Text.Trim(), out var retry)) retry = 1;

            var itemsRaw = TxtOpcDaItems.Text;
            var parameters = new Dictionary<string, string>();

            var lines = itemsRaw.Split(new[] { '\r', '\n', ';' }, StringSplitOptions.RemoveEmptyEntries);
            int count = 1;
            foreach (var line in lines)
            {
                var trimmed = line.Trim();
                if (string.IsNullOrEmpty(trimmed)) continue;

                if (trimmed.Contains("="))
                {
                    var parts = trimmed.Split(new[] { '=' }, 2);
                    parameters[parts[0].Trim()] = parts[1].Trim();
                }
                else
                {
                    parameters[$"Item_{count++}"] = trimmed;
                }
            }

            if (string.IsNullOrEmpty(serverProgId))
            {
                MessageBox.Show("Please specify the OPC DA Server ProgID.", "Validation", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            SetStatus("Executing OPC Classic DA Read...", true);

            await ExecuteWithLoopAsync(async (token) =>
            {
                var stopwatch = Stopwatch.StartNew();
                LogMessage("=================================================================");
                LogMessage($"[OPC DA] Connecting to Server '{serverProgId}' at '{targetIp}' ({deviceId})");
                LogMessage($"[OPC DA] Total configured tags: {parameters.Count}");

                await Task.Run(() =>
                {
                    try
                    {
                        if (token.IsCancellationRequested) return;

                        string errorMessage = string.Empty;
                        OPCRes opcResponse = _opcDaService.Read(deviceId, serverProgId, targetIp, parameters, out errorMessage, retry);

                        if (opcResponse != null)
                        {
                            LogMessage("[OPC DA] [RESPONSE]");
                            if (opcResponse.Resultado != null && opcResponse.Resultado.Count > 0)
                            {
                                LogMessage($"[OPC DA] [OK] Successfully read {opcResponse.Resultado.Count} tag(s):");
                                foreach (var item in opcResponse.Resultado)
                                {
                                    LogMessage($"  Tag: {item.Nombre} => Value: {item.Valor} | Quality: {item.Calidad} | Timestamp: {item.Fecha}");
                                }
                            }

                            if (opcResponse.Falla != null && opcResponse.Falla.Count > 0)
                            {
                                LogMessage($"[OPC DA] [FAILURES]: {opcResponse.Falla.Count}");
                                foreach (var falla in opcResponse.Falla)
                                {
                                    LogMessage($"  Failure: {falla}");
                                }
                            }

                            if (opcResponse.Alarma != null && opcResponse.Alarma.Count > 0)
                            {
                                LogMessage($"[OPC DA] [ALARMS]: {opcResponse.Alarma.Count}");
                            }
                        }
                        else
                        {
                            LogMessage("[OPC DA] [ERROR] No response from OPC DA server.");
                            if (!string.IsNullOrEmpty(errorMessage))
                            {
                                LogMessage($"[OPC DA] Error Detail: {errorMessage}");
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        LogMessage($"[OPC DA] [EXCEPTION] {ex.Message}");
                    }
                });

                stopwatch.Stop();
                TxtExecutionTime.Text = $"Duration: {stopwatch.ElapsedMilliseconds} ms";
            });
        }

        #endregion

        #region REST API (GET)

        private void CmbRestPreset_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (TxtRestUrl == null || TxtRestToken == null) return;

            switch (CmbRestPreset.SelectedIndex)
            {
                case 0: // salud
                    TxtRestUrl.Text = "https://10.147.17.40:8443/api/v1/salud";
                    TxtRestToken.Text = "nHtcSV9_UBgoMZBapk5nGeRSYEmzFuW5euIonWlviJ4";
                    CmbRestAuthType.SelectedIndex = 0;
                    break;
                case 1: // estado
                    TxtRestUrl.Text = "https://10.147.17.40:8443/api/v1/estado";
                    TxtRestToken.Text = "nHtcSV9_UBgoMZBapk5nGeRSYEmzFuW5euIonWlviJ4";
                    CmbRestAuthType.SelectedIndex = 0;
                    break;
                case 2: // anfitrion
                    TxtRestUrl.Text = "https://10.147.17.40:8443/api/v1/anfitrion";
                    TxtRestToken.Text = "nHtcSV9_UBgoMZBapk5nGeRSYEmzFuW5euIonWlviJ4";
                    CmbRestAuthType.SelectedIndex = 0;
                    break;
                case 3: // vms
                    TxtRestUrl.Text = "https://10.147.17.40:8443/api/v1/vms";
                    TxtRestToken.Text = "nHtcSV9_UBgoMZBapk5nGeRSYEmzFuW5euIonWlviJ4";
                    CmbRestAuthType.SelectedIndex = 0;
                    break;
                case 4: // volumes
                    TxtRestUrl.Text = "https://10.147.17.40:8443/api/v1/volumenes";
                    TxtRestToken.Text = "nHtcSV9_UBgoMZBapk5nGeRSYEmzFuW5euIonWlviJ4";
                    CmbRestAuthType.SelectedIndex = 0;
                    break;
                case 5: // checkpoints
                    TxtRestUrl.Text = "https://10.147.17.40:8443/api/v1/checkpoints";
                    TxtRestToken.Text = "nHtcSV9_UBgoMZBapk5nGeRSYEmzFuW5euIonWlviJ4";
                    CmbRestAuthType.SelectedIndex = 0;
                    break;
                case 6: // alarms
                    TxtRestUrl.Text = "https://10.147.17.40:8443/api/v1/alarmas";
                    TxtRestToken.Text = "nHtcSV9_UBgoMZBapk5nGeRSYEmzFuW5euIonWlviJ4";
                    CmbRestAuthType.SelectedIndex = 0;
                    break;
                case 7: // server
                    TxtRestUrl.Text = "https://10.147.17.40:8443/api/v1/servidor";
                    TxtRestToken.Text = "nHtcSV9_UBgoMZBapk5nGeRSYEmzFuW5euIonWlviJ4";
                    CmbRestAuthType.SelectedIndex = 0;
                    break;
                case 8: // history
                    TxtRestUrl.Text = "https://10.147.17.40:8443/api/v1/historia";
                    TxtRestToken.Text = "nHtcSV9_UBgoMZBapk5nGeRSYEmzFuW5euIonWlviJ4";
                    CmbRestAuthType.SelectedIndex = 0;
                    break;
                case 9: // events
                    TxtRestUrl.Text = "https://10.147.17.40:8443/api/v1/eventos";
                    TxtRestToken.Text = "nHtcSV9_UBgoMZBapk5nGeRSYEmzFuW5euIonWlviJ4";
                    CmbRestAuthType.SelectedIndex = 0;
                    break;
                case 10: // aim - health
                    TxtRestUrl.Text = "https://10.147.17.248:8444/api/v1/health";
                    TxtRestToken.Text = "STDAxPkZZl3N6x3uQLq_sACYAT-lWBO1kHe_hiO5m9o";
                    CmbRestAuthType.SelectedIndex = 0;
                    break;
            }
        }

        private async void BtnRunRest_Click(object sender, RoutedEventArgs e)
        {
            var url = TxtRestUrl.Text.Trim();
            var token = TxtRestToken.Text.Trim();
            var authMode = CmbRestAuthType.SelectedIndex; // 0=Bearer, 1=X-API-KEY, 2=ApiKey, 3=None

            if (!int.TryParse(TxtRestTimeout.Text.Trim(), out var timeoutMs))
            {
                timeoutMs = 5000;
            }

            if (string.IsNullOrEmpty(url))
            {
                MessageBox.Show("Please specify the target REST URL.", "Validation", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            SetStatus("Sending HTTP GET Request...", true);

            await ExecuteWithLoopAsync(async (cancellationToken) =>
            {
                var stopwatch = Stopwatch.StartNew();
                LogMessage("=================================================================");
                LogMessage($"[REST API] GET Request to: {url}");
                LogMessage($"[REST API] Auth Mode: {(authMode == 0 ? "Bearer Token" : authMode == 1 ? "X-API-KEY Header" : authMode == 2 ? "ApiKey Header" : "None")}");

                await Task.Run(async () =>
                {
                    try
                    {
                        if (cancellationToken.IsCancellationRequested) return;

                        var builder = HttpServiceBuilder.Create()
                            .WithBaseUrl(url)
                            .WithTimeoutMilliseconds(timeoutMs)
                            .AllowSelfSignedCertificates(true);

                        if (!string.IsNullOrEmpty(token))
                        {
                            if (authMode == 0) // Bearer
                            {
                                builder.WithBearerToken(token);
                            }
                            else if (authMode == 1) // X-API-KEY
                            {
                                builder.WithApiKey("X-API-KEY", token);
                            }
                            else if (authMode == 2) // ApiKey
                            {
                                builder.WithApiKey("ApiKey", token);
                            }
                        }
                        else
                        {
                            builder.WithoutAuth();
                        }

                        var httpService = builder.Build();
                        var result = await httpService.GetAsync<string>(string.Empty, cancellationToken);

                        if (result.IsSuccess)
                        {
                            var content = result.Value ?? string.Empty;
                            LogMessage($"[REST API] [RESPONSE] OK");
                            LogMessage($"[REST API] Content Length: {content.Length} characters");
                            LogMessage("[REST API] [OK] Payload:");
                            try
                            {
                                var parsedJson = Newtonsoft.Json.Linq.JToken.Parse(content);
                                LogMessage(parsedJson.ToString(Newtonsoft.Json.Formatting.Indented));
                            }
                            catch
                            {
                                LogMessage(content);
                            }
                        }
                        else
                        {
                            var errMsg = string.Join("; ", result.Errors ?? new List<string>());
                            LogMessage($"[REST API] [ERROR] Request failed: {errMsg}");
                        }
                    }
                    catch (OperationCanceledException)
                    {
                        throw;
                    }
                    catch (Exception ex)
                    {
                        LogMessage($"[REST API] [EXCEPTION] {ex.Message}");
                    }
                });

                stopwatch.Stop();
                TxtExecutionTime.Text = $"Duration: {stopwatch.ElapsedMilliseconds} ms";
            });
        }

        #endregion

        #region MQTT Broker Test

        private async void BtnRunMqtt_Click(object sender, RoutedEventArgs e)
        {
            var host = TxtMqttHost.Text.Trim();
            if (string.IsNullOrEmpty(host))
            {
                MessageBox.Show("Please specify the MQTT Broker Host/IP.", "Validation", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (!int.TryParse(TxtMqttPort.Text.Trim(), out var port)) port = 1883;
            var clientId = TxtMqttClientId.Text.Trim();
            var useTls = ChkMqttUseTls.IsChecked == true;
            var username = TxtMqttUser.Text.Trim();
            var password = GetPassword(TxtMqttPassword, TxtMqttPasswordVisible);
            var topic = TxtMqttTopic.Text.Trim();
            var payload = TxtMqttPayload.Text;
            var qosIdx = CmbMqttQos.SelectedIndex;
            var qos = qosIdx == 0 ? MqttQualityOfServiceLevel.AtMostOnce :
                     (qosIdx == 2 ? MqttQualityOfServiceLevel.ExactlyOnce : MqttQualityOfServiceLevel.AtLeastOnce);

            SetStatus("Connecting & Publishing to MQTT...", true);

            await ExecuteWithLoopAsync(async (cancellationToken) =>
            {
                var stopwatch = Stopwatch.StartNew();
                LogMessage("=================================================================");
                LogMessage($"[MQTT] Connecting to Broker {host}:{port} (TLS: {useTls}, User: '{username}')");

                await Task.Run(async () =>
                {
                    MqttNetService mqttService = null;
                    try
                    {
                        if (cancellationToken.IsCancellationRequested) return;

                        var clientConfig = MqttClientBuilder.Create()
                            .WithBroker(host, port)
                            .WithClientId(string.IsNullOrEmpty(clientId) ? null : clientId)
                            .WithCredentials(username, password)
                            .WithQos(qosIdx == 0 ? MqttQos.AtMostOnce : (qosIdx == 2 ? MqttQos.ExactlyOnce : MqttQos.AtLeastOnce))
                            .BuildConfiguration();

                        if (useTls)
                        {
                            clientConfig.UseTls = true;
                            clientConfig.AllowUntrustedCertificates = true;
                        }

                        mqttService = new MqttNetService(clientConfig);

                        bool receivedEcho = false;
                        string receivedPayload = null;

                        mqttService.DataReceived += (s, data) =>
                        {
                            if (data != null && data.Topic == topic)
                            {
                                receivedEcho = true;
                                receivedPayload = data.Payload;
                            }
                        };

                        LogMessage($"[MQTT] Initializing connection (ClientId: {clientId})...");
                        await mqttService.ConnectAsync(cancellationToken);
                        LogMessage($"[MQTT] [OK] Successfully connected to broker {host}:{port}.");

                        // Subscribe to topic to verify round-trip
                        LogMessage($"[MQTT] Subscribing to topic: '{topic}' with QoS: {qos}...");
                        await mqttService.SubscribeAsync(new[] { topic }, cancellationToken);
                        LogMessage($"[MQTT] [OK] Subscribed successfully to '{topic}'.");

                        // Publish message
                        LogMessage($"[MQTT] Publishing payload ({payload.Length} bytes) to '{topic}'...");
                        await mqttService.PublishAsync(topic, payload, cancellationToken);
                        LogMessage("[MQTT] [OK] Message published successfully.");

                        // Wait briefly for echo verification
                        for (int i = 0; i < 15; i++)
                        {
                            if (receivedEcho) break;
                            await Task.Delay(100);
                        }

                        if (receivedEcho)
                        {
                            LogMessage($"[MQTT] [VERIFIED] Message loopback echo received on topic '{topic}':");
                            LogMessage($"[MQTT] Echo Payload: {receivedPayload}");
                        }
                        else
                        {
                            LogMessage($"[MQTT] [INFO] Message published. (No instant echo detected within 1.5s)");
                        }
                    }
                    catch (Exception ex)
                    {
                        LogMessage($"[MQTT] [EXCEPTION] {ex.Message}");
                    }
                    finally
                    {
                        if (mqttService != null && mqttService.IsConnected)
                        {
                            try { await mqttService.DisconnectAsync(); } catch { }
                            LogMessage("[MQTT] Connection closed.");
                        }
                    }
                });

                stopwatch.Stop();
                TxtExecutionTime.Text = $"Duration: {stopwatch.ElapsedMilliseconds} ms";
            });
        }

        #endregion

        #region Wonderware / AVEVA Historian Test

        private async void BtnRunHistorian_Click(object sender, RoutedEventArgs e)
        {
            var server = TxtHistorianServer.Text.Trim();
            if (string.IsNullOrEmpty(server))
            {
                MessageBox.Show("Please specify the Historian SQL Server/Instance.", "Validation", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var database = TxtHistorianDatabase.Text.Trim();
            if (string.IsNullOrEmpty(database)) database = "Runtime";
            if (!int.TryParse(TxtHistorianTimeout.Text.Trim(), out var timeoutSec)) timeoutSec = 15;

            var user = TxtHistorianUser.Text.Trim();
            var password = GetPassword(TxtHistorianPassword, TxtHistorianPasswordVisible);
            var isIntegrated = ChkHistorianIntegrated.IsChecked == true;

            var rawTags = TxtHistorianTags.Text;
            var tagList = rawTags.Split(new[] { ',', ';', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                                 .Select(t => t.Trim())
                                 .Where(t => !string.IsNullOrEmpty(t))
                                 .ToList();

            if (tagList.Count == 0)
            {
                MessageBox.Show("Please specify at least one tag name to query.", "Validation", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            SetStatus("Connecting & Querying AVEVA Historian...", true);

            await ExecuteWithLoopAsync(async (cancellationToken) =>
            {
                var stopwatch = Stopwatch.StartNew();
                LogMessage("=================================================================");
                LogMessage($"[Historian WW] Connecting to {server} / DB: '{database}' (Timeout: {timeoutSec}s)");

                await Task.Run(async () =>
                {
                    try
                    {
                        if (cancellationToken.IsCancellationRequested) return;

                        var builder = DbConnectionBuilder.Create(DatabaseEngineType.SqlServer)
                            .WithServer(server)
                            .WithDatabase(database)
                            .WithTimeout(timeoutSec);

                        if (isIntegrated)
                        {
                            builder.WithIntegratedSecurity(true);
                        }
                        else
                        {
                            builder.WithCredentials(user, password);
                        }

                        string connStr = builder.Build();

                        LogMessage($"[Historian WW] Initializing WWHistorianService with {tagList.Count} tag(s)...");
                        var historian = new WWHistorianService(connStr);

                        var result = await historian.GetLiveValuesAsync(tagList, cancellationToken);

                        if (result != null && result.IsSuccess && result.Value != null)
                        {
                            LogMessage($"[Historian WW] [OK] Query succeeded. Retrieved {result.Value.Count} record(s):");
                            foreach (var val in result.Value)
                            {
                                LogMessage($"  Tag: {val.Tag} | Value: {val.Valor} {val.Unit} | Quality: {val.Quality} ({val.QualityDetail}) | Time: {val.Actualizacion:yyyy-MM-dd HH:mm:ss.fff}");
                            }
                        }
                        else
                        {
                            LogMessage($"[Historian WW] [ERROR] Query failed: {result?.Error ?? "Unknown error"}");
                        }
                    }
                    catch (Exception ex)
                    {
                        LogMessage($"[Historian WW] [EXCEPTION] {ex.Message}");
                    }
                });

                stopwatch.Stop();
                TxtExecutionTime.Text = $"Duration: {stopwatch.ElapsedMilliseconds} ms";
            });
        }

        #endregion

        #region 11. Trellix / McAfee ePO Diagnostics

        private async void BtnRunEpo_Click(object sender, RoutedEventArgs e)
        {
            BtnRunEpo.IsEnabled = false;
            try
            {
                var server = TxtEpoServer.Text.Trim();
                var database = TxtEpoDatabase.Text.Trim();
                var user = TxtEpoUser.Text.Trim();
                var password = GetPassword(TxtEpoPassword, TxtEpoPasswordVisible);
                var isIntegrated = ChkEpoIntegrated.IsChecked == true;
                int opIndex = CmbEpoOperation.SelectedIndex;
                int timeoutSec = int.TryParse(TxtEpoTimeout.Text.Trim(), out var t) ? t : 15;

                if (string.IsNullOrEmpty(server))
                {
                    LogMessage("[ePO] [ERROR] Server address/instance cannot be empty.");
                    return;
                }

                var stopwatch = Stopwatch.StartNew();
                LogMessage($"[ePO] Starting ePO diagnostics on {server} / {database} (Op: {opIndex})...");

                await Task.Run(() =>
                {
                    try
                    {
                        var builder = DbConnectionBuilder.Create(DatabaseEngineType.SqlServer)
                            .WithServer(server)
                            .WithDatabase(database)
                            .WithTimeout(timeoutSec)
                            .WithSslOptions(trustServerCertificate: true, encrypt: false);

                        if (isIntegrated)
                        {
                            builder.WithIntegratedSecurity(true);
                        }
                        else
                        {
                            builder.WithCredentials(user, password);
                        }

                        string connStr = builder.Build();

                        var engine = new MsSqlEngine(connStr);
                        var epoRepo = new EpoRepository(engine);

                        switch (opIndex)
                        {
                            case 0: // 1. Test Connection
                                LogMessage($"[ePO] Testing DB connection (Ping)...");
                                var pingResult = epoRepo.TestConnection(timeoutSec);
                                if (pingResult.IsSuccess && pingResult.Value)
                                {
                                    LogMessage($"[ePO] [OK] Successfully connected to ePO database '{database}' on '{server}'.");
                                }
                                else
                                {
                                    LogMessage($"[ePO] [ERROR] Connection test failed: {pingResult.Error}");
                                }
                                break;

                            case 1: // 2. Equipment Counts
                                LogMessage($"[ePO] Querying equipment counts (Managed, Windows, With AV)...");
                                var eqResult = epoRepo.GetEquipmentCounts();
                                if (eqResult.IsSuccess && eqResult.Value != null)
                                {
                                    LogMessage($"[ePO] [OK] Retrieved {eqResult.Value.Count} branch node(s):");
                                    foreach (var eq in eqResult.Value.Take(25))
                                    {
                                        LogMessage($"  Branch: {eq.GroupPath} | Managed: {eq.Managed} | Windows: {eq.Windows} | With AV: {eq.WithAntivirus}");
                                    }
                                    if (eqResult.Value.Count > 25)
                                    {
                                        LogMessage($"  ... and {eqResult.Value.Count - 25} more branches.");
                                    }
                                }
                                else
                                {
                                    LogMessage($"[ePO] [ERROR] Query failed: {eqResult?.Error ?? "Unknown error"}");
                                }
                                break;

                            case 2: // 3. Antivirus Products
                                LogMessage($"[ePO] Querying Antivirus Products & DAT version signatures...");
                                var avResult = epoRepo.GetAntivirusProducts();
                                if (avResult.IsSuccess && avResult.Value != null)
                                {
                                    LogMessage($"[ePO] [OK] Retrieved {avResult.Value.Count} node(s) with Antivirus:");
                                    foreach (var av in avResult.Value.Take(25))
                                    {
                                        LogMessage($"  Node: {av.Equipo} ({av.GroupPath}) | Product: {av.ProductCode} v{av.ProductVersion} | DAT: {av.ContentVersion} ({av.DATDate:yyyy-MM-dd})");
                                    }
                                    if (avResult.Value.Count > 25)
                                    {
                                        LogMessage($"  ... and {avResult.Value.Count - 25} more nodes.");
                                    }
                                }
                                else
                                {
                                    LogMessage($"[ePO] [ERROR] Query failed: {avResult?.Error ?? "Unknown error"}");
                                }
                                break;

                            case 3: // 4. Nodes Without Antivirus
                                LogMessage($"[ePO] Querying nodes missing Antivirus protection...");
                                var noAvResult = epoRepo.GetNodesWithoutAntivirus();
                                if (noAvResult.IsSuccess && noAvResult.Value != null)
                                {
                                    LogMessage($"[ePO] [OK] Found {noAvResult.Value.Count} unprotected node(s):");
                                    foreach (var node in noAvResult.Value.Take(25))
                                    {
                                        LogMessage($"  Unprotected Node: {node.Equipo} | OS: {node.OSType} | Path: {node.GroupPath}");
                                    }
                                    if (noAvResult.Value.Count > 25)
                                    {
                                        LogMessage($"  ... and {noAvResult.Value.Count - 25} more unprotected nodes.");
                                    }
                                }
                                else
                                {
                                    LogMessage($"[ePO] [ERROR] Query failed: {noAvResult?.Error ?? "Unknown error"}");
                                }
                                break;

                            case 4: // 5. Policy Compliance Summary
                                LogMessage($"[ePO] Querying policy compliance summary...");
                                var summaryResult = epoRepo.GetPolicyComplianceSummary();
                                if (summaryResult.IsSuccess && summaryResult.Value != null)
                                {
                                    LogMessage($"[ePO] [OK] Policy compliance summary ({summaryResult.Value.Count} items):");
                                    foreach (var s in summaryResult.Value.Take(25))
                                    {
                                        string status = s.ChartColor == 1 ? "Compliant" : "Non-Compliant";
                                        LogMessage($"  Path: {s.GroupPath} | Status: {status} | Count: {s.Conteo}");
                                    }
                                }
                                else
                                {
                                    LogMessage($"[ePO] [ERROR] Query failed: {summaryResult?.Error ?? "Unknown error"}");
                                }
                                break;

                            case 5: // 6. Unenforced Policies Details
                                LogMessage($"[ePO] Querying unenforced policies details...");
                                var unResult = epoRepo.GetUnenforcedPolicies();
                                if (unResult.IsSuccess && unResult.Value != null)
                                {
                                    LogMessage($"[ePO] [OK] Retrieved {unResult.Value.Count} unenforced policy instance(s):");
                                    foreach (var item in unResult.Value.Take(25))
                                    {
                                        LogMessage($"  Node: {item.Equipo} | Feature: {item.FeatureTextID} | Policy: {item.PolicyName} | Enforced: {item.Enforced}");
                                    }
                                    if (unResult.Value.Count > 25)
                                    {
                                        LogMessage($"  ... and {unResult.Value.Count - 25} more items.");
                                    }
                                }
                                else
                                {
                                    LogMessage($"[ePO] [ERROR] Query failed: {unResult?.Error ?? "Unknown error"}");
                                }
                                break;
                        }
                    }
                    catch (Exception ex)
                    {
                        LogMessage($"[ePO] [EXCEPTION] {ex.Message}");
                    }
                });

                stopwatch.Stop();
                TxtExecutionTime.Text = $"Duration: {stopwatch.ElapsedMilliseconds} ms";
            }
            finally
            {
                BtnRunEpo.IsEnabled = true;
            }
        }

        #endregion

        #region Configuration Persistence (config.json)

        private const string ConfigFileName = "config.json";

        public class AppSettings
        {
            // ICMP
            public string IcmpDeviceId { get; set; } = "icmp_device_01";
            public string IcmpIp { get; set; } = "192.168.50.241";
            public string IcmpTimeout { get; set; } = "2000";
            public string IcmpAttempts { get; set; } = "3";

            // WMI
            public string WmiIp { get; set; } = "127.0.0.1";
            public string WmiUser { get; set; } = "";
            public string WmiPassword { get; set; } = "";
            public string WmiPort { get; set; } = "0";
            public string WmiNamespace { get; set; } = @"root\cimv2";
            public int WmiPresetIndex { get; set; } = 0;
            public string WmiQuery { get; set; } = "SELECT Caption, Version, FreePhysicalMemory, TotalVisibleMemorySize FROM Win32_OperatingSystem";

            // SNMP
            public string SnmpDeviceId { get; set; } = "switch_core";
            public string SnmpIp { get; set; } = "192.168.50.241";
            public string SnmpPort { get; set; } = "161";
            public int SnmpVersionIndex { get; set; } = 2; // v3
            public int SnmpOperationIndex { get; set; } = 0; // GET
            public string SnmpCommunity { get; set; } = "public";
            public string SnmpUser { get; set; } = "axl";
            public string SnmpAuthPass { get; set; } = "";
            public string SnmpPrivPass { get; set; } = "";
            public int SnmpAuthProtoIndex { get; set; } = 0;
            public int SnmpPrivProtoIndex { get; set; } = 0;
            public string SnmpContext { get; set; } = "EPSON";
            public string SnmpOids { get; set; } = "1.3.6.1.2.1.1.1.0, 1.3.6.1.2.1.1.3.0, 1.3.6.1.2.1.1.5.0";
            public string SnmpTimeout { get; set; } = "3000";

            // iLO Redfish
            public string IloRedfishIp { get; set; } = "192.168.50.240";
            public string IloRedfishUser { get; set; } = "Administrator";
            public string IloRedfishPassword { get; set; } = "";

            // iLO SNMP
            public string IloSnmpDeviceId { get; set; } = "ilo_server_01";
            public string IloSnmpIp { get; set; } = "192.168.50.241";
            public string IloSnmpPort { get; set; } = "161";
            public int IloSnmpVersionIndex { get; set; } = 2; // v3
            public string IloSnmpUser { get; set; } = "axl";
            public string IloSnmpAuthPass { get; set; } = "";
            public string IloSnmpPrivPass { get; set; } = "";
            public string IloSnmpCommunity { get; set; } = "public";
            public string IloSnmpContext { get; set; } = "";
            public int IloSnmpAuthProtoIndex { get; set; } = 0;
            public int IloSnmpPrivProtoIndex { get; set; } = 0;
            public string IloSnmpTimeout { get; set; } = "3000";

            // OPC UA
            public string OpcUaEndpoint { get; set; } = "opc.tcp://localhost:4840";
            public string OpcUaUser { get; set; } = "";
            public string OpcUaPassword { get; set; } = "";
            public string OpcUaTimeout { get; set; } = "5000";
            public string OpcUaNodes { get; set; } = "ns=3;i=1007, ns=3;i=1002, ns=3;i=1006";

            // OPC DA
            public string OpcDaDeviceId { get; set; } = "opc_da_node_01";
            public string OpcDaIp { get; set; } = "127.0.0.1";
            public string OpcDaServerName { get; set; } = "Graybox.Simulator.1";
            public string OpcDaRetry { get; set; } = "1";
            public string OpcDaItems { get; set; } = "Tag1=numeric.random.double\nTag2=numeric.saw.double";

            // REST
            public int RestPresetIndex { get; set; } = 0;
            public int RestAuthTypeIndex { get; set; } = 0;
            public string RestUrl { get; set; } = "https://10.147.17.40:8443/api/v1/salud";
            public string RestToken { get; set; } = "nHtcSV9_UBgoMZBapk5nGeRSYEmzFuW5euIonWlviJ4";
            public string RestTimeout { get; set; } = "5000";

            // MQTT
            public string MqttHost { get; set; } = "10.147.17.18";
            public string MqttPort { get; set; } = "1883";
            public string MqttClientId { get; set; } = "AuraTesterClient";
            public bool MqttUseTls { get; set; } = false;
            public string MqttUser { get; set; } = "otms-mqtt";
            public string MqttPassword { get; set; } = "";
            public string MqttTopic { get; set; } = "aura/diagnostics/ping";
            public int MqttQosIndex { get; set; } = 1;
            public string MqttPayload { get; set; } = "{'status': 'online', 'source': 'AuraProtocolTester', 'test': true}";

            // Historian WW
            public string HistorianServer { get; set; } = @"127.0.0.1\HISTORIAN";
            public string HistorianDatabase { get; set; } = "Runtime";
            public string HistorianTimeout { get; set; } = "15";
            public string HistorianUser { get; set; } = "sa";
            public string HistorianPassword { get; set; } = "";
            public bool HistorianIntegrated { get; set; } = false;
            public string HistorianTags { get; set; } = "SysTimeSec, SysTimeMin, SysPulse1Sec";

            // Trellix / McAfee ePO
            public string EpoServer { get; set; } = @"127.0.0.1\EPOSERVER";
            public string EpoDatabase { get; set; } = "ePO_SERVER";
            public string EpoTimeout { get; set; } = "15";
            public string EpoUser { get; set; } = "sa";
            public string EpoPassword { get; set; } = "";
            public bool EpoIntegrated { get; set; } = false;
            public int EpoOperationIndex { get; set; } = 0;

            // Monitor
            public bool PollingLoop { get; set; } = false;
            public string PollingInterval { get; set; } = "5";
        }

        private void LoadConfiguration()
        {
            try
            {
                var configPath = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, ConfigFileName);
                if (!System.IO.File.Exists(configPath)) return;

                var json = System.IO.File.ReadAllText(configPath);
                var settings = JsonConvert.DeserializeObject<AppSettings>(json);
                if (settings == null) return;

                // ICMP
                if (settings.IcmpDeviceId != null) TxtIcmpDeviceId.Text = settings.IcmpDeviceId;
                if (settings.IcmpIp != null) TxtIcmpIp.Text = settings.IcmpIp;
                if (settings.IcmpTimeout != null) TxtIcmpTimeout.Text = settings.IcmpTimeout;
                if (settings.IcmpAttempts != null) TxtIcmpAttempts.Text = settings.IcmpAttempts;

                // WMI
                if (settings.WmiIp != null) TxtWmiIp.Text = settings.WmiIp;
                if (settings.WmiUser != null) TxtWmiUser.Text = settings.WmiUser;
                if (settings.WmiPassword != null) SetPassword(TxtWmiPassword, TxtWmiPasswordVisible, settings.WmiPassword);
                if (settings.WmiPort != null) TxtWmiPort.Text = settings.WmiPort;
                if (settings.WmiNamespace != null) TxtWmiNamespace.Text = settings.WmiNamespace;
                if (settings.WmiPresetIndex >= 0 && settings.WmiPresetIndex < CmbWmiPreset.Items.Count) CmbWmiPreset.SelectedIndex = settings.WmiPresetIndex;
                if (settings.WmiQuery != null) TxtWmiQuery.Text = settings.WmiQuery;

                // SNMP
                if (settings.SnmpDeviceId != null) TxtSnmpDeviceId.Text = settings.SnmpDeviceId;
                if (settings.SnmpIp != null) TxtSnmpIp.Text = settings.SnmpIp;
                if (settings.SnmpPort != null) TxtSnmpPort.Text = settings.SnmpPort;
                if (settings.SnmpVersionIndex >= 0 && settings.SnmpVersionIndex < CmbSnmpVersion.Items.Count) CmbSnmpVersion.SelectedIndex = settings.SnmpVersionIndex;
                if (settings.SnmpOperationIndex >= 0 && settings.SnmpOperationIndex < CmbSnmpOperation.Items.Count) CmbSnmpOperation.SelectedIndex = settings.SnmpOperationIndex;
                if (settings.SnmpCommunity != null) TxtSnmpCommunity.Text = settings.SnmpCommunity;
                if (settings.SnmpUser != null) TxtSnmpUser.Text = settings.SnmpUser;
                if (settings.SnmpAuthPass != null) SetPassword(TxtSnmpAuthPass, TxtSnmpAuthPassVisible, settings.SnmpAuthPass);
                if (settings.SnmpPrivPass != null) SetPassword(TxtSnmpPrivPass, TxtSnmpPrivPassVisible, settings.SnmpPrivPass);
                if (settings.SnmpAuthProtoIndex >= 0 && settings.SnmpAuthProtoIndex < CmbSnmpAuthProto.Items.Count) CmbSnmpAuthProto.SelectedIndex = settings.SnmpAuthProtoIndex;
                if (settings.SnmpPrivProtoIndex >= 0 && settings.SnmpPrivProtoIndex < CmbSnmpPrivProto.Items.Count) CmbSnmpPrivProto.SelectedIndex = settings.SnmpPrivProtoIndex;
                if (settings.SnmpContext != null) TxtSnmpContext.Text = settings.SnmpContext;
                if (settings.SnmpOids != null) TxtSnmpOids.Text = settings.SnmpOids;
                if (settings.SnmpTimeout != null) TxtSnmpTimeout.Text = settings.SnmpTimeout;

                // iLO Redfish
                if (settings.IloRedfishIp != null) TxtIloRedfishIp.Text = settings.IloRedfishIp;
                if (settings.IloRedfishUser != null) TxtIloRedfishUser.Text = settings.IloRedfishUser;
                if (settings.IloRedfishPassword != null) SetPassword(TxtIloRedfishPassword, TxtIloRedfishPasswordVisible, settings.IloRedfishPassword);

                // iLO SNMP
                if (settings.IloSnmpDeviceId != null) TxtIloSnmpDeviceId.Text = settings.IloSnmpDeviceId;
                if (settings.IloSnmpIp != null) TxtIloSnmpIp.Text = settings.IloSnmpIp;
                if (settings.IloSnmpPort != null) TxtIloSnmpPort.Text = settings.IloSnmpPort;
                if (settings.IloSnmpVersionIndex >= 0 && settings.IloSnmpVersionIndex < CmbIloSnmpVersion.Items.Count) CmbIloSnmpVersion.SelectedIndex = settings.IloSnmpVersionIndex;
                if (settings.IloSnmpUser != null) TxtIloSnmpUser.Text = settings.IloSnmpUser;
                if (settings.IloSnmpAuthPass != null) SetPassword(TxtIloSnmpAuthPass, TxtIloSnmpAuthPassVisible, settings.IloSnmpAuthPass);
                if (settings.IloSnmpPrivPass != null) SetPassword(TxtIloSnmpPrivPass, TxtIloSnmpPrivPassVisible, settings.IloSnmpPrivPass);
                if (settings.IloSnmpCommunity != null) TxtIloSnmpCommunity.Text = settings.IloSnmpCommunity;
                if (settings.IloSnmpContext != null) TxtIloSnmpContext.Text = settings.IloSnmpContext;
                if (settings.IloSnmpAuthProtoIndex >= 0 && settings.IloSnmpAuthProtoIndex < CmbIloSnmpAuthProto.Items.Count) CmbIloSnmpAuthProto.SelectedIndex = settings.IloSnmpAuthProtoIndex;
                if (settings.IloSnmpPrivProtoIndex >= 0 && settings.IloSnmpPrivProtoIndex < CmbIloSnmpPrivProto.Items.Count) CmbIloSnmpPrivProto.SelectedIndex = settings.IloSnmpPrivProtoIndex;
                if (settings.IloSnmpTimeout != null) TxtIloSnmpTimeout.Text = settings.IloSnmpTimeout;

                // OPC UA
                if (settings.OpcUaEndpoint != null) TxtOpcUaEndpoint.Text = settings.OpcUaEndpoint;
                if (settings.OpcUaUser != null) TxtOpcUaUser.Text = settings.OpcUaUser;
                if (settings.OpcUaPassword != null) SetPassword(TxtOpcUaPassword, TxtOpcUaPasswordVisible, settings.OpcUaPassword);
                if (settings.OpcUaTimeout != null) TxtOpcUaTimeout.Text = settings.OpcUaTimeout;
                if (settings.OpcUaNodes != null) TxtOpcUaNodes.Text = settings.OpcUaNodes;

                // OPC DA
                if (settings.OpcDaDeviceId != null) TxtOpcDaDeviceId.Text = settings.OpcDaDeviceId;
                if (settings.OpcDaIp != null) TxtOpcDaIp.Text = settings.OpcDaIp;
                if (settings.OpcDaServerName != null) TxtOpcDaServerName.Text = settings.OpcDaServerName;
                if (settings.OpcDaRetry != null) TxtOpcDaRetry.Text = settings.OpcDaRetry;
                if (settings.OpcDaItems != null) TxtOpcDaItems.Text = settings.OpcDaItems;

                // REST
                if (settings.RestPresetIndex >= 0 && settings.RestPresetIndex < CmbRestPreset.Items.Count) CmbRestPreset.SelectedIndex = settings.RestPresetIndex;
                if (settings.RestAuthTypeIndex >= 0 && settings.RestAuthTypeIndex < CmbRestAuthType.Items.Count) CmbRestAuthType.SelectedIndex = settings.RestAuthTypeIndex;
                if (settings.RestUrl != null) TxtRestUrl.Text = settings.RestUrl;
                if (settings.RestToken != null) TxtRestToken.Text = settings.RestToken;
                if (settings.RestTimeout != null) TxtRestTimeout.Text = settings.RestTimeout;

                // MQTT
                if (settings.MqttHost != null) TxtMqttHost.Text = settings.MqttHost;
                if (settings.MqttPort != null) TxtMqttPort.Text = settings.MqttPort;
                if (settings.MqttClientId != null) TxtMqttClientId.Text = settings.MqttClientId;
                if (settings.MqttTopic != null) TxtMqttTopic.Text = settings.MqttTopic;
                if (settings.MqttUser != null) TxtMqttUser.Text = settings.MqttUser;
                if (settings.MqttPassword != null) SetPassword(TxtMqttPassword, TxtMqttPasswordVisible, settings.MqttPassword);
                if (settings.MqttPayload != null) TxtMqttPayload.Text = settings.MqttPayload;
                ChkMqttUseTls.IsChecked = settings.MqttUseTls;
                if (settings.MqttQosIndex >= 0 && settings.MqttQosIndex < CmbMqttQos.Items.Count) CmbMqttQos.SelectedIndex = settings.MqttQosIndex;

                // Historian
                if (settings.HistorianServer != null) TxtHistorianServer.Text = settings.HistorianServer;
                if (settings.HistorianDatabase != null) TxtHistorianDatabase.Text = settings.HistorianDatabase;
                if (settings.HistorianTags != null) TxtHistorianTags.Text = settings.HistorianTags;
                if (settings.HistorianUser != null) TxtHistorianUser.Text = settings.HistorianUser;
                if (settings.HistorianPassword != null) SetPassword(TxtHistorianPassword, TxtHistorianPasswordVisible, settings.HistorianPassword);
                ChkHistorianIntegrated.IsChecked = settings.HistorianIntegrated;
                if (settings.HistorianTimeout != null) TxtHistorianTimeout.Text = settings.HistorianTimeout;

                // ePO
                if (settings.EpoServer != null) TxtEpoServer.Text = settings.EpoServer;
                if (settings.EpoDatabase != null) TxtEpoDatabase.Text = settings.EpoDatabase;
                if (settings.EpoUser != null) TxtEpoUser.Text = settings.EpoUser;
                if (settings.EpoPassword != null) SetPassword(TxtEpoPassword, TxtEpoPasswordVisible, settings.EpoPassword);
                ChkEpoIntegrated.IsChecked = settings.EpoIntegrated;
                if (settings.EpoOperationIndex >= 0 && settings.EpoOperationIndex < CmbEpoOperation.Items.Count) CmbEpoOperation.SelectedIndex = settings.EpoOperationIndex;
                if (settings.EpoTimeout != null) TxtEpoTimeout.Text = settings.EpoTimeout;

                // Monitor
                ChkContinuousPolling.IsChecked = settings.PollingLoop;
                if (settings.PollingInterval != null) TxtPollingInterval.Text = settings.PollingInterval;

                LogMessage("[CONFIG] Device profiles and user parameters loaded from config.json.");
            }
            catch (Exception ex)
            {
                LogMessage($"[CONFIG WARNING] Failed to load config.json: {ex.Message}");
            }
        }

        private void SaveConfiguration()
        {
            try
            {
                var settings = new AppSettings
                {
                    // ICMP
                    IcmpDeviceId = TxtIcmpDeviceId.Text.Trim(),
                    IcmpIp = TxtIcmpIp.Text.Trim(),
                    IcmpTimeout = TxtIcmpTimeout.Text.Trim(),
                    IcmpAttempts = TxtIcmpAttempts.Text.Trim(),

                    // WMI
                    WmiIp = TxtWmiIp.Text.Trim(),
                    WmiUser = TxtWmiUser.Text.Trim(),
                    WmiPassword = GetPassword(TxtWmiPassword, TxtWmiPasswordVisible),
                    WmiPort = TxtWmiPort.Text.Trim(),
                    WmiNamespace = TxtWmiNamespace.Text.Trim(),
                    WmiPresetIndex = CmbWmiPreset.SelectedIndex,
                    WmiQuery = TxtWmiQuery.Text.Trim(),

                    // SNMP
                    SnmpDeviceId = TxtSnmpDeviceId.Text.Trim(),
                    SnmpIp = TxtSnmpIp.Text.Trim(),
                    SnmpPort = TxtSnmpPort.Text.Trim(),
                    SnmpVersionIndex = CmbSnmpVersion.SelectedIndex,
                    SnmpOperationIndex = CmbSnmpOperation.SelectedIndex,
                    SnmpCommunity = TxtSnmpCommunity.Text.Trim(),
                    SnmpUser = TxtSnmpUser.Text.Trim(),
                    SnmpAuthPass = GetPassword(TxtSnmpAuthPass, TxtSnmpAuthPassVisible),
                    SnmpPrivPass = GetPassword(TxtSnmpPrivPass, TxtSnmpPrivPassVisible),
                    SnmpAuthProtoIndex = CmbSnmpAuthProto.SelectedIndex,
                    SnmpPrivProtoIndex = CmbSnmpPrivProto.SelectedIndex,
                    SnmpContext = TxtSnmpContext.Text.Trim(),
                    SnmpOids = TxtSnmpOids.Text.Trim(),
                    SnmpTimeout = TxtSnmpTimeout.Text.Trim(),

                    // iLO Redfish
                    IloRedfishIp = TxtIloRedfishIp.Text.Trim(),
                    IloRedfishUser = TxtIloRedfishUser.Text.Trim(),
                    IloRedfishPassword = GetPassword(TxtIloRedfishPassword, TxtIloRedfishPasswordVisible),

                    // iLO SNMP
                    IloSnmpDeviceId = TxtIloSnmpDeviceId.Text.Trim(),
                    IloSnmpIp = TxtIloSnmpIp.Text.Trim(),
                    IloSnmpPort = TxtIloSnmpPort.Text.Trim(),
                    IloSnmpVersionIndex = CmbIloSnmpVersion.SelectedIndex,
                    IloSnmpUser = TxtIloSnmpUser.Text.Trim(),
                    IloSnmpAuthPass = GetPassword(TxtIloSnmpAuthPass, TxtIloSnmpAuthPassVisible),
                    IloSnmpPrivPass = GetPassword(TxtIloSnmpPrivPass, TxtIloSnmpPrivPassVisible),
                    IloSnmpCommunity = TxtIloSnmpCommunity.Text.Trim(),
                    IloSnmpContext = TxtIloSnmpContext.Text.Trim(),
                    IloSnmpAuthProtoIndex = CmbIloSnmpAuthProto.SelectedIndex,
                    IloSnmpPrivProtoIndex = CmbIloSnmpPrivProto.SelectedIndex,
                    IloSnmpTimeout = TxtIloSnmpTimeout.Text.Trim(),

                    // OPC UA
                    OpcUaEndpoint = TxtOpcUaEndpoint.Text.Trim(),
                    OpcUaUser = TxtOpcUaUser.Text.Trim(),
                    OpcUaPassword = GetPassword(TxtOpcUaPassword, TxtOpcUaPasswordVisible),
                    OpcUaTimeout = TxtOpcUaTimeout.Text.Trim(),
                    OpcUaNodes = TxtOpcUaNodes.Text.Trim(),

                    // OPC DA
                    OpcDaDeviceId = TxtOpcDaDeviceId.Text.Trim(),
                    OpcDaIp = TxtOpcDaIp.Text.Trim(),
                    OpcDaServerName = TxtOpcDaServerName.Text.Trim(),
                    OpcDaRetry = TxtOpcDaRetry.Text.Trim(),
                    OpcDaItems = TxtOpcDaItems.Text.Trim(),

                    // REST
                    RestPresetIndex = CmbRestPreset.SelectedIndex,
                    RestAuthTypeIndex = CmbRestAuthType.SelectedIndex,
                    RestUrl = TxtRestUrl.Text.Trim(),
                    RestToken = TxtRestToken.Text.Trim(),
                    RestTimeout = TxtRestTimeout.Text.Trim(),

                    // MQTT
                    MqttHost = TxtMqttHost.Text.Trim(),
                    MqttPort = TxtMqttPort.Text.Trim(),
                    MqttClientId = TxtMqttClientId.Text.Trim(),
                    MqttTopic = TxtMqttTopic.Text.Trim(),
                    MqttUser = TxtMqttUser.Text.Trim(),
                    MqttPassword = GetPassword(TxtMqttPassword, TxtMqttPasswordVisible),
                    MqttPayload = TxtMqttPayload.Text.Trim(),
                    MqttUseTls = ChkMqttUseTls.IsChecked == true,
                    MqttQosIndex = CmbMqttQos.SelectedIndex,

                    // Historian
                    HistorianServer = TxtHistorianServer.Text.Trim(),
                    HistorianDatabase = TxtHistorianDatabase.Text.Trim(),
                    HistorianTags = TxtHistorianTags.Text.Trim(),
                    HistorianUser = TxtHistorianUser.Text.Trim(),
                    HistorianPassword = GetPassword(TxtHistorianPassword, TxtHistorianPasswordVisible),
                    HistorianIntegrated = ChkHistorianIntegrated.IsChecked == true,
                    HistorianTimeout = TxtHistorianTimeout.Text.Trim(),

                    // ePO
                    EpoServer = TxtEpoServer.Text.Trim(),
                    EpoDatabase = TxtEpoDatabase.Text.Trim(),
                    EpoUser = TxtEpoUser.Text.Trim(),
                    EpoPassword = GetPassword(TxtEpoPassword, TxtEpoPasswordVisible),
                    EpoIntegrated = ChkEpoIntegrated.IsChecked == true,
                    EpoOperationIndex = CmbEpoOperation.SelectedIndex,
                    EpoTimeout = TxtEpoTimeout.Text.Trim(),

                    // Monitor
                    PollingLoop = ChkContinuousPolling.IsChecked == true,
                    PollingInterval = TxtPollingInterval.Text.Trim()
                };

                var configPath = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, ConfigFileName);
                var json = JsonConvert.SerializeObject(settings, Formatting.Indented);
                System.IO.File.WriteAllText(configPath, json);
            }
            catch
            {
                // Silent on exit
            }
        }

        private void Window_Closing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            if (_cts != null && !_cts.IsCancellationRequested)
            {
                _cts.Cancel();
            }
            SaveConfiguration();
        }

        #endregion
    }
}