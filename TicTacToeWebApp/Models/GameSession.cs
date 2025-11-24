using System;
using System.Collections.Generic;

namespace TicTacToeWebApp.Models
{
    public class GameSession
    {
        public int Id { get; set; }

        public string Status { get; set; } = "in_progress"; // in_progress | finished | aborted

        public DateTime StartedAt { get; set; } = DateTime.UtcNow;
        public DateTime? FinishedAt { get; set; }

        public int? WinnerUserAccountId { get; set; }
        public UserAccount? WinnerUserAccount { get; set; }

        public ICollection<GameParticipant> Participants { get; set; } = new List<GameParticipant>();
        public ICollection<GameMove> Moves { get; set; } = new List<GameMove>();
    }
}
