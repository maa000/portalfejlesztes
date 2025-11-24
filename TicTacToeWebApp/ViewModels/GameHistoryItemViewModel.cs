using System;

namespace TicTacToeWebApp.ViewModels
{
    public class GameHistoryItemViewModel
    {
        public int GameSessionId { get; set; }
        public DateTime StartedAt { get; set; }
        public DateTime? FinishedAt { get; set; }

        public string OpponentName { get; set; } = string.Empty;
        public string Result { get; set; } = string.Empty; // Nyertél / Vesztettél / Döntetlen
        public string FinalBoard { get; set; } = string.Empty; // 9 karakter: pl. "XOX_OX___"
        public int MovesCount { get; set; }
    }
}

