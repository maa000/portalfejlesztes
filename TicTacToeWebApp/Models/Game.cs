using System;

namespace TicTacToeWebApp.Models
{
    public class Game
    {
        public string Id { get; set; } = Guid.NewGuid().ToString();

        public string Player1Id { get; set; } = string.Empty;
        public string Player2Id { get; set; } = string.Empty;

        // aktuálisan lépő userId (string formában)
        public string CurrentPlayerId { get; set; } = string.Empty;

        // 9 karakter: '_' vagy 'X' / 'O'
        public string BoardState { get; set; } = "_________";

        // "Waiting" | "Playing" | "Finished"
        public string Status { get; set; } = "Waiting";

        // győztes userId (string), üres ha döntetlen
        public string WinnerId { get; set; } = string.Empty;

        public Player? Player1 { get; set; }
        public Player? Player2 { get; set; }
    }
}
