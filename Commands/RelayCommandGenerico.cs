using System.Windows.Input;

namespace GrafhoGameHub.Commands {
    public class RelayCommand<T> : ICommand {
        private readonly Action<T?> _executar;
        private readonly Func<T?, bool>? _podeExecutar;

        public RelayCommand(
            Action<T?> executar,
            Func<T?, bool>? podeExecutar = null) {
            _executar = executar;
            _podeExecutar = podeExecutar;
        }

        public bool CanExecute(object? parameter) {
            if (_podeExecutar == null) {
                return true;
            }

            return _podeExecutar(
                (T?)parameter
            );
        }

        public void Execute(object? parameter) {
            _executar(
                (T?)parameter
            );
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