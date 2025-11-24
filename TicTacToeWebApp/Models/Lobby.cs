using System;
using System.Collections.Generic;

namespace TicTacToeWebApp.Models
{
    public class Lobby
    {
        public int Id { get; set; }

        public string Name { get; set; } = null!;
        public string Status { get; set; } = "waiting";  // waiting | full | in_game | closed
        public int MaxPlayers { get; set; } = 2;

        public int OwnerUserId { get; set; }
        public UserAccount OwnerUser { get; set; } = null!;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public ICollection<LobbyMember> Members { get; set; } = new List<LobbyMember>();
    }
}
