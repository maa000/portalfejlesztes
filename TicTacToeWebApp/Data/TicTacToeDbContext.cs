using Microsoft.EntityFrameworkCore;
using TicTacToeWebApp.Models;
using System.Linq;

namespace TicTacToeWebApp.Data
{
    public class TicTacToeDbContext : DbContext
    {
        public TicTacToeDbContext(DbContextOptions<TicTacToeDbContext> options)
            : base(options)
        {
        }

        public DbSet<UserAccount> UserAccounts => Set<UserAccount>();
        public DbSet<Lobby> Lobbies => Set<Lobby>();
        public DbSet<LobbyMember> LobbyMembers => Set<LobbyMember>();
        public DbSet<GameSession> GameSessions => Set<GameSession>();
        public DbSet<GameParticipant> GameParticipants => Set<GameParticipant>();
        public DbSet<GameMove> GameMoves => Set<GameMove>();
        public DbSet<MatchmakingEvent> MatchmakingEvents => Set<MatchmakingEvent>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // UserAccount: username + email egyediek
            modelBuilder.Entity<UserAccount>(entity =>
            {
                entity.HasIndex(u => u.UserName).IsUnique();
                entity.HasIndex(u => u.Email).IsUnique();
            });

            // LobbyMember: egy user csak egyszer lehet egy lobbyban
            modelBuilder.Entity<LobbyMember>(entity =>
            {
                entity.HasIndex(lm => new { lm.LobbyId, lm.UserAccountId }).IsUnique();
            });

            // GameParticipant: egy user csak egyszer egy meccsben, egy szimbólummal
            modelBuilder.Entity<GameParticipant>(entity =>
            {
                entity.HasIndex(gp => new { gp.GameSessionId, gp.UserAccountId }).IsUnique();
                entity.HasIndex(gp => new { gp.GameSessionId, gp.Symbol }).IsUnique();
            });

            // GameMove: egy lépésszám + egy mező csak egyszer
            modelBuilder.Entity<GameMove>(entity =>
            {
                entity.HasIndex(m => new { m.GameSessionId, m.MoveNumber }).IsUnique();
                entity.HasIndex(m => new { m.GameSessionId, m.RowIndex, m.ColumnIndex }).IsUnique();
            });

            // >>> Itt a lényeg: minden FK-nál TILTSUK a cascade delete-et <<<
            foreach (var fk in modelBuilder.Model
                         .GetEntityTypes()
                         .SelectMany(e => e.GetForeignKeys()))
            {
                fk.DeleteBehavior = DeleteBehavior.Restrict; // = SQL-ben NO ACTION
            }
        }
    }
}
