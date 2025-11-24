namespace TicTacToeWebApp.Models
{
    public class GameParticipant
    {
        public int Id { get; set; }

        public int GameSessionId { get; set; }
        public GameSession GameSession { get; set; } = null!;

        public int UserAccountId { get; set; }
        public UserAccount UserAccount { get; set; } = null!;

        public char Symbol { get; set; }  // 'X' vagy 'O'
        public bool IsStarter { get; set; }
    }
}
