using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using MuzykaApp.ViewModels;
using System.Windows.Media;

namespace MuzykaApp
{
    public partial class MainWindow : Window
    {
        public MainWindow()
        {
            InitializeComponent();
            WindowState = WindowState.Maximized;
        }
    }
}
