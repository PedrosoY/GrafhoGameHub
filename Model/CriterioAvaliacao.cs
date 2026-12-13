using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;

namespace GrafhoGameHub.Model {
    public class CriterioAvaliacao :
        INotifyPropertyChanged {
        public string NomeCriterio { get; set; }
            = string.Empty;


        private double _nota;

        public double Nota {
            get => _nota;

            set {
                _nota = value;

                OnPropertyChanged();

                CommandManager
                    .InvalidateRequerySuggested();
            }
        }


        public event PropertyChangedEventHandler?
            PropertyChanged;


        protected void OnPropertyChanged(
            [CallerMemberName]
            string? nomePropriedade = null) {
            PropertyChanged?.Invoke(
                this,
                new PropertyChangedEventArgs(
                    nomePropriedade
                )
            );
        }
    }
}