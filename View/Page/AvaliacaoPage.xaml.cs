using System.Windows.Controls;
using GrafhoGameHub.ViewModel;

namespace GrafhoGameHub.View.Page {
    public partial class AvaliacaoPage :
        System.Windows.Controls.Page {
        public AvaliacaoPage(
            MainViewModel viewModel) {
            InitializeComponent();

            DataContext = viewModel;
        }
    }
}