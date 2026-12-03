using System;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Security;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace InfoPC;

public partial class DashboardWindow : Window
{
    private readonly Preferences _preferences;
    private readonly Action _refresh;
    private readonly MetricRow[] _rows;

    internal DashboardWindow(Preferences preferences, Action refresh)
    {
        _preferences = preferences;
        _refresh = refresh;
        _rows = Reading.Empty.Select(reading => new MetricRow(reading, preferences[reading.Metric])).ToArray();
        InitializeComponent();
        DataContext = _rows;

        try
        {
            StartupCheck.IsChecked = Preferences.StartsWithWindows();
        }
        catch (Exception exception) when (IsSettingsError(exception))
        {
            StartupCheck.IsEnabled = false;
            Feedback.Text = "Le réglage de démarrage Windows est inaccessible.";
        }
    }

    internal void UpdateReadings(Reading[] readings)
    {
        foreach (Reading reading in readings)
            _rows[(int)reading.Metric].UpdateReading(reading);
    }

    private void AlertClicked(object sender, RoutedEventArgs e)
    {
        var control = (CheckBox)sender;
        var row = (MetricRow)control.DataContext;
        SaveAlert(row, control.IsChecked == true, row.Threshold);
        control.IsChecked = row.Enabled;
    }

    private void ThresholdLostFocus(object sender, KeyboardFocusChangedEventArgs e) => SaveThreshold((TextBox)sender);

    private void ThresholdKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key != Key.Enter)
            return;

        SaveThreshold((TextBox)sender);
        e.Handled = true;
    }

    private void SaveThreshold(TextBox input)
    {
        if (input.DataContext is not MetricRow row)
            return;

        int maximum = Preferences.MaximumThreshold(row.Metric);
        if (!int.TryParse(input.Text, out int threshold) || threshold < 1 || threshold > maximum)
            Feedback.Text = $"Le seuil doit être compris entre 1 et {maximum} {row.Unit}.";
        else if (threshold != row.Threshold)
            SaveAlert(row, row.Enabled, threshold);

        input.Text = row.Threshold.ToString();
    }

    private void SaveAlert(MetricRow row, bool enabled, int threshold)
    {
        try
        {
            _preferences.Set(row.Metric, enabled, threshold);
        }
        catch (Exception exception) when (IsSettingsError(exception))
        {
            Feedback.Text = "Impossible d’enregistrer ce réglage.";
            return;
        }

        Feedback.Text = string.Empty;
        row.UpdatePreference(_preferences[row.Metric]);
        _refresh();
    }

    private void StartupClicked(object sender, RoutedEventArgs e)
    {
        bool enabled = StartupCheck.IsChecked == true;
        try
        {
            Preferences.SetStartsWithWindows(enabled);
            Feedback.Text = string.Empty;
        }
        catch (Exception exception) when (IsSettingsError(exception))
        {
            StartupCheck.IsChecked = !enabled;
            Feedback.Text = "Impossible de modifier le démarrage Windows.";
        }
    }

    private static bool IsSettingsError(Exception exception) =>
        exception is IOException or UnauthorizedAccessException or SecurityException;

    private sealed class MetricRow(Reading reading, AlertPreference preference) : INotifyPropertyChanged
    {
        private Reading _reading = reading;
        private AlertPreference _preference = preference;

        public event PropertyChangedEventHandler? PropertyChanged;
        public Metric Metric => _reading.Metric;
        public string Name => _reading.Name;
        public string Unit => _reading.Unit;
        public string Display => _reading.Display;
        public string Detail => _reading.Detail ?? (_reading.Value is null ? "Mesure indisponible" : string.Empty);
        public bool Enabled => _preference.Enabled;
        public int Threshold => _preference.Threshold;
        public string AlertName => $"Alerte {Name}";
        public string ThresholdName => $"Seuil {Name} en {Unit}";

        public void UpdateReading(Reading current)
        {
            if (_reading == current)
                return;

            _reading = current;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Display)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Detail)));
        }

        public void UpdatePreference(AlertPreference current)
        {
            _preference = current;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Enabled)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Threshold)));
        }
    }
}
