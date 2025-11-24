using System;
using System.Collections.Generic;

namespace TicTacToeWebApp.Models
{
    public class UserAccount
    {
        public int Id { get; set; }

        public string UserName { get; set; } = null!;
        public string Email { get; set; } = null!;
        public string PasswordHash { get; set; } = null!;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? LastLoginAt { get; set; }

        public ICollection<LobbyMember> LobbyMembers { get; set; } = new List<LobbyMember>();
        public ICollection<GameParticipant> GameParticipants { get; set; } = new List<GameParticipant>();
    }
}
