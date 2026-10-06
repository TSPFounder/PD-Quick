using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace PDQStudio.Views
{
    public partial class WorldCard : UserControl
    {
        public WorldCard()
        {
            InitializeComponent();
        }

        public static readonly DependencyProperty RemoveWorldCommandProperty =
            DependencyProperty.Register(nameof(RemoveWorldCommand), typeof(ICommand),
                typeof(WorldCard), new PropertyMetadata(null));

        public ICommand? RemoveWorldCommand
        {
            get => (ICommand?)GetValue(RemoveWorldCommandProperty);
            set => SetValue(RemoveWorldCommandProperty, value);
        }

        public static readonly DependencyProperty RenameWorldCommandProperty =
            DependencyProperty.Register(nameof(RenameWorldCommand), typeof(ICommand),
                typeof(WorldCard), new PropertyMetadata(null));

        public ICommand? RenameWorldCommand
        {
            get => (ICommand?)GetValue(RenameWorldCommandProperty);
            set => SetValue(RenameWorldCommandProperty, value);
        }

        public static readonly DependencyProperty OpenWorldCommandProperty =
            DependencyProperty.Register(nameof(OpenWorldCommand), typeof(ICommand),
                typeof(WorldCard), new PropertyMetadata(null));

        public ICommand? OpenWorldCommand
        {
            get => (ICommand?)GetValue(OpenWorldCommandProperty);
            set => SetValue(OpenWorldCommandProperty, value);
        }
    }
}
