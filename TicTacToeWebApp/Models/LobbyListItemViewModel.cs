namespace TicTacToeWebApp.Models
{
    public class LobbyListItemViewModel
    {
        public int Id { get; set; }
        public string Name { get; set; } = default!;
        public string Status { get; set; } = default!;
        public int MaxPlayers { get; set; }
        public DateTime CreatedAt { get; set; }
    }
}
