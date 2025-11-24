using System;

namespace TicTacToeWebApp.Models
{
    public class MatchmakingEvent
    {
        public long Id { get; set; }

        public int UserAccountId { get; set; }
        public UserAccount UserAccount { get; set; } = null!;

        public string Action { get; set; } = null!; // 'enqueue' | 'dequeue' | 'matched'
        public string QueueName { get; set; } = "default";

        public int? RelatedUserAccountId { get; set; }
        public UserAccount? RelatedUserAccount { get; set; }

        public int? GameSessionId { get; set; }
        public GameSession? GameSession { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
