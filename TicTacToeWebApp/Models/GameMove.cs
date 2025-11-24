using System;

namespace TicTacToeWebApp.Models
{
    public class GameMove
    {
        public long Id { get; set; }

        public int GameSessionId { get; set; }
        public GameSession GameSession { get; set; } = null!;

        public int UserAccountId { get; set; }
        public UserAccount UserAccount { get; set; } = null!;

        public int MoveNumber { get; set; }     // 1..9
        public byte RowIndex { get; set; }      // 0..2
        public byte ColumnIndex { get; set; }   // 0..2

        public DateTime PlayedAt { get; set; } = DateTime.UtcNow;
    }
}
