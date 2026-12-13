using System.Windows.Input;

namespace GrafhoGameHub.Commands {
    public class RelayCommand : ICommand {
        private readonly Action _executar;
        private readonly Func<bool>? _podeExecutar;

        public RelayCommand(
            Action executar,
            Func<bool>? podeExecutar = null) {
            _executar = executar;

            _podeExecutar = podeExecutar;
        }

        public bool CanExecute(object? parameter) {
            return _podeExecutar == null
                || _podeExecutar();
        }

        public void Execute(object? parameter) {
            _executar();
        }

        public event EventHandler? CanExecuteChanged {
            add {
                CommandManager.RequerySuggested += value;
            }

            remove {
                CommandManager.RequerySuggested -= value;
            }
        }
    }
}