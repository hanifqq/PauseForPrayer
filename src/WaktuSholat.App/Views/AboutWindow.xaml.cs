using System;
using System.Globalization;
using System.Windows;
using System.Windows.Input;
using WaktuSholat.Core.Localization;

namespace WaktuSholat.App.Views;

public partial class AboutWindow : Window
{
    private readonly string _versionText;
    private string _language;

    public AboutWindow(string language, string versionText)
    {
        InitializeComponent();

        _language = string.IsNullOrWhiteSpace(language) ? "id" : language;
        _versionText = string.IsNullOrWhiteSpace(versionText) ? "1.0.0" : versionText;

        ApplyLocalization();
    }

    public void UpdateLanguage(string language)
    {
        _language = string.IsNullOrWhiteSpace(language) ? "id" : language;
        ApplyLocalization();
    }

    private void ApplyLocalization()
    {
        Title = Strings.Get("AboutWindowTitle", _language);
        AppNameTextBlock.Text = Strings.Get("AppTitle", _language);
        VersionTextBlock.Text = string.Format(
            CultureInfo.InvariantCulture,
            Strings.Get("AboutVersionFormat", _language),
            _versionText);
        StoryTextBlock.Text = Strings.Get("AboutStory", _language);
        DeveloperLabelTextBlock.Text = Strings.Get("AboutDeveloperLabel", _language);
        DeveloperNameTextBlock.Text = Strings.Get("AboutDeveloperName", _language);
        CloseButton.Content = Strings.Get("CommonClose", _language);
    }

    private void OnWindowPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            Close();
        }
    }

    private void OnCloseClick(object sender, RoutedEventArgs e)
    {
        Close();
    }
}
