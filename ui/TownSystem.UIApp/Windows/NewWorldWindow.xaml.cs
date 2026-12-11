using System.Windows;

namespace TownSystem.UIApp.Windows;

public partial class NewWorldWindow : Window
{
    public NewWorldWindow()
    {
        InitializeComponent();
    }

    public int Seed { get; private set; } = 42;

    public int MapWidth { get; private set; } = 100;

    public int MapHeight { get; private set; } = 100;

    private void OnCreateClick(object sender, RoutedEventArgs e)
    {
        if (!int.TryParse(SeedTextBox.Text, out int seed))
        {
            ErrorText.Text = "Seed должен быть целым числом.";
            return;
        }

        if (!int.TryParse(WidthTextBox.Text, out int width) || width < 10 || width > 500)
        {
            ErrorText.Text = "Ширина должна быть в диапазоне от 10 до 500.";
            return;
        }

        if (!int.TryParse(HeightTextBox.Text, out int height) || height < 10 || height > 500)
        {
            ErrorText.Text = "Высота должна быть в диапазоне от 10 до 500.";
            return;
        }

        Seed = seed;
        MapWidth = width;
        MapHeight = height;
        DialogResult = true;
    }
}