using System;

namespace TicTacToeWebApp.Models
{
    public class LobbyMember
    {
        public int Id { get; set; }

        public int LobbyId { get; set; }
        public Lobby Lobby { get; set; } = null!;

        public int UserAccountId { get; set; }
        public UserAccount UserAccount { get; set; } = null!;

        public bool IsHost { get; set; }
        public DateTime JoinedAt { get; set; } = DateTime.UtcNow;
    }
}
