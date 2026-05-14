using System.Windows;
using AutoRebarDetailing.ViewModels;

namespace AutoRebarDetailing.Views
{
    public partial class AutoRebarDetailingView : Window
    {
        public AutoRebarDetailingView(AutoRebarDetailingViewModel viewModel)
        {
            InitializeComponent();
            DataContext = viewModel;

            // Gắn hàm đóng cửa sổ vào Action của ViewModel
            if (viewModel.CloseAction == null)
            {
                viewModel.CloseAction = new System.Action(() => this.Close());
            }
        }
    }
}