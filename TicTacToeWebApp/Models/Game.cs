namespace TicTacToeWebApp.Models
{
    public class Game
    {
        public string Id { get; set; } = Guid.NewGuid().ToString();
        public string Player1Id { get; set; } = string.Empty;
        public string Player2Id { get; set; } = string.Empty;
        public string CurrentPlayerId { get; set; } = string.Empty;
        public string BoardState { get; set; } = "_________"; // 9 underscores = empty board
        public string Status { get; set; } = "Waiting"; // Waiting, Playing, Finished
        public string WinnerId { get; set; } = string.Empty;

        
        public Player Player1 { get; set; }
        public Player Player2 { get; set; }
    }
}
