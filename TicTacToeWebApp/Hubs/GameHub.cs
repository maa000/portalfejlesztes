using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using TicTacToeWebApp.Data;
using TicTacToeWebApp.Models;

namespace TicTacToeWebApp.Hubs
{
    [Authorize]
    public class GameHub : Hub
    {
        private readonly TicTacToeDbContext _db;

        // connectionId -> runtime Player info
        private static readonly ConcurrentDictionary<string, Player> PlayersByConnection =
            new ConcurrentDictionary<string, Player>();

        // gameSessionId -> runtime Game (board, currentPlayer stb.)
        private static readonly ConcurrentDictionary<int, Game> ActiveGames =
            new ConcurrentDictionary<int, Game>();

        // userId -> aktív gameSessionId (csak a két játékosra!)
        private static readonly Dictionary<int, int> CurrentGameByUserId = new();

        // lobbyId -> aktív gameSessionId (hogy lobby ID-ből vissza lehessen térni a játékba)
        private static readonly Dictionary<int, int> ActiveGameByLobbyId = new();


        public GameHub(TicTacToeDbContext db)
        {
            _db = db;
        }

        // -------------------------------------------------------
        // Helper metódusok
        // -------------------------------------------------------

        private int GetCurrentUserId()
        {
            var claim = Context.User?.FindFirst(ClaimTypes.NameIdentifier);
            if (claim == null)
                throw new HubException("User is not authenticated.");

            if (!int.TryParse(claim.Value, out var id))
                throw new HubException("Invalid user id claim.");

            return id;
        }

        private Task<UserAccount> GetCurrentUserAsync()
        {
            var id = GetCurrentUserId();
            return _db.UserAccounts.FirstAsync(u => u.Id == id);
        }

        private static string GetLobbyGroupName(int lobbyId) => $"lobby-{lobbyId}";
        private static string GetGameGroupName(int gameSessionId) => $"game-{gameSessionId}";

        private static bool IsPlayerOfGame(Game? game, int userId)
        {
            if (game == null) return false;
            var uid = userId.ToString();
            return game.Player1Id == uid || game.Player2Id == uid;
        }

        /// <summary>
        /// Állapot kiküldése a hívónak. forceViewer = true esetén mindig nézőnek számít.
        /// </summary>
        private Task SendGameStateToCaller(int gameSessionId, int currentUserId, bool forceViewer = false)
        {
            if (!ActiveGames.TryGetValue(gameSessionId, out var game))
                throw new HubException("Game is not active in memory.");

            var isParticipant =
                !forceViewer &&
                (game.Player1Id == currentUserId.ToString() ||
                 game.Player2Id == currentUserId.ToString());

            string winnerName = string.Empty;
            if (!string.IsNullOrEmpty(game.WinnerId))
            {
                if (game.Player1 != null && game.Player1.Id == game.WinnerId)
                    winnerName = game.Player1.Username;
                else if (game.Player2 != null && game.Player2.Id == game.WinnerId)
                    winnerName = game.Player2.Username;
            }

            return Clients.Caller.SendAsync(
                "GameState",
                gameSessionId,
                game.Player1?.Username ?? "Player 1",
                game.Player2?.Username ?? "Player 2",
                game.BoardState,
                game.Status,
                game.CurrentPlayerId,
                game.WinnerId,
                winnerName,
                isParticipant
            );
        }

        public Task<int> GetMyUserId()
        {
            return Task.FromResult(GetCurrentUserId());
        }

        // -------------------------------------------------------
        // Connection lifecycle
        // -------------------------------------------------------

        public override async Task OnConnectedAsync()
        {
            await base.OnConnectedAsync();

            int userId;
            try
            {
                userId = GetCurrentUserId();
            }
            catch
            {
                // nincs bejelentkezve -> nincs mit reconnectelni
                return;
            }

            var user = await _db.UserAccounts.FirstAsync(u => u.Id == userId);

            var player = new Player
            {
                Id = user.Id.ToString(),
                Username = user.UserName,
                ConnectionId = Context.ConnectionId,
                JoinedAt = DateTime.UtcNow
            };

            PlayersByConnection[Context.ConnectionId] = player;

            // Ha volt már aktív játék ehhez a userhez, tegyük vissza a game groupba
            if (CurrentGameByUserId.TryGetValue(userId, out var gameSessionId))
            {
                ActiveGames.TryGetValue(gameSessionId, out var game);

                var gameGroup = GetGameGroupName(gameSessionId);
                if (IsPlayerOfGame(game, userId))
                {
                    await Groups.AddToGroupAsync(Context.ConnectionId, gameGroup);
                }

                // reconnect -> teljes állapot vissza
                await SendGameStateToCaller(gameSessionId, userId);
            }
        }

        public override async Task OnDisconnectedAsync(Exception? exception)
        {
            PlayersByConnection.TryRemove(Context.ConnectionId, out _);
            await base.OnDisconnectedAsync(exception);
        }

        // -------------------------------------------------------
        // Lobby funkciók
        // -------------------------------------------------------

        public async Task<int> CreateLobby(string? lobbyName = null)
        {
            var userId = GetCurrentUserId();
            var user = await _db.UserAccounts.FirstAsync(u => u.Id == userId);

            var lobby = new Lobby
            {
                Name = string.IsNullOrWhiteSpace(lobbyName)
                    ? $"{user.UserName} lobbyja"
                    : lobbyName,
                OwnerUserId = userId,
                Status = "waiting",
                MaxPlayers = 2
            };

            var member = new LobbyMember
            {
                Lobby = lobby,
                UserAccountId = userId,
                IsHost = true
            };

            _db.Lobbies.Add(lobby);
            _db.LobbyMembers.Add(member);
            await _db.SaveChangesAsync();

            var groupName = GetLobbyGroupName(lobby.Id);
            await Groups.AddToGroupAsync(Context.ConnectionId, groupName);

            await Clients.Caller.SendAsync("LobbyCreated", lobby.Id, lobby.Name);

            return lobby.Id;
        }

        /// <summary>
        /// Lobby join:
        ///  - waiting: normál csatlakozás
        ///  - in_game: csak az a 2 játékos léphet vissza, és rögtön megkapja a GameState-et
        /// </summary>
        public async Task JoinLobby(int lobbyId)
        {
            var userId = GetCurrentUserId();
            var user = await _db.UserAccounts.FirstAsync(u => u.Id == userId);

            var lobby = await _db.Lobbies
                .Include(l => l.Members)
                .FirstOrDefaultAsync(l => l.Id == lobbyId);

            if (lobby == null)
                throw new HubException("Lobby not found.");

            // ---- Ha a lobby épp játékban van -> reconnect próbálkozás ----
            if (lobby.Status == "in_game")
            {
                if (!ActiveGameByLobbyId.TryGetValue(lobbyId, out var gameSessionId))
                    throw new HubException("Lobby is in game, but active match was not found.");

                if (!ActiveGames.TryGetValue(gameSessionId, out var game))
                    throw new HubException("Active game is not in memory.");

                if (!IsPlayerOfGame(game, userId))
                    throw new HubException("This lobby already has a match in progress. Only the original players may rejoin.");

                // oké, ő az egyik eredeti játékos -> visszarakjuk a game group-ba
                await Groups.AddToGroupAsync(Context.ConnectionId, GetLobbyGroupName(lobbyId));
                await Groups.AddToGroupAsync(Context.ConnectionId, GetGameGroupName(gameSessionId));

                // és megkapja a teljes state-et
                await SendGameStateToCaller(gameSessionId, userId);
                return;
            }

            // ---- waiting állapot -> normál join ----
            if (lobby.Members.Count >= lobby.MaxPlayers)
                throw new HubException("Lobby is full.");

            var alreadyMember = lobby.Members.Any(m => m.UserAccountId == userId);
            if (!alreadyMember)
            {
                var member = new LobbyMember
                {
                    LobbyId = lobby.Id,
                    UserAccountId = userId,
                    IsHost = false
                };
                _db.LobbyMembers.Add(member);
                await _db.SaveChangesAsync();
            }

            var group = GetLobbyGroupName(lobby.Id);
            await Groups.AddToGroupAsync(Context.ConnectionId, group);

            await Clients.Group(group)
                .SendAsync("PlayerJoinedLobby", lobby.Id, user.UserName);
        }

        public async Task LeaveLobby(int lobbyId)
        {
            var userId = GetCurrentUserId();

            var lobby = await _db.Lobbies
                .Include(l => l.Members)
                .FirstOrDefaultAsync(l => l.Id == lobbyId);

            if (lobby == null)
                return;

            var member = lobby.Members.FirstOrDefault(m => m.UserAccountId == userId);
            if (member != null)
                _db.LobbyMembers.Remove(member);

            await _db.SaveChangesAsync();

            // új owner, ha a most kilépő volt az
            if (lobby.OwnerUserId == userId)
            {
                var newOwner = lobby.Members
                    .OrderBy(m => m.JoinedAt)
                    .FirstOrDefault();

                if (newOwner != null)
                    lobby.OwnerUserId = newOwner.UserAccountId;
            }

            // Lobbyn csak akkor töröljük, ha SENKI nem maradt benne
            if (!lobby.Members.Any())
            {
                _db.Lobbies.Remove(lobby);
            }

            await _db.SaveChangesAsync();

            await Groups.RemoveFromGroupAsync(Context.ConnectionId, GetLobbyGroupName(lobbyId));
        }

        // -------------------------------------------------------
        // Game indítás lobbyból
        // -------------------------------------------------------

        public async Task<int> StartGameFromLobby(int lobbyId)
        {
            var userId = GetCurrentUserId();

            var lobby = await _db.Lobbies
                .Include(l => l.Members)
                    .ThenInclude(m => m.UserAccount)
                .FirstOrDefaultAsync(l => l.Id == lobbyId);

            if (lobby == null)
                throw new HubException("Lobby not found.");

            if (lobby.Members.Count != 2)
                throw new HubException("Game requires exactly 2 players.");

            if (lobby.OwnerUserId != userId)
                throw new HubException("Only lobby owner can start the game.");

            var players = lobby.Members
                .OrderBy(m => m.JoinedAt)
                .ToList();

            var p1 = players[0].UserAccount;
            var p2 = players[1].UserAccount;

            var gameSession = new GameSession
            {
                Status = "in_progress",
                StartedAt = DateTime.UtcNow
            };

            var gp1 = new GameParticipant
            {
                GameSession = gameSession,
                UserAccountId = p1.Id,
                Symbol = 'X',
                IsStarter = true
            };

            var gp2 = new GameParticipant
            {
                GameSession = gameSession,
                UserAccountId = p2.Id,
                Symbol = 'O',
                IsStarter = false
            };

            _db.GameSessions.Add(gameSession);
            _db.GameParticipants.AddRange(gp1, gp2);

            lobby.Status = "in_game";

            await _db.SaveChangesAsync(); // itt kap Id-t

            var game = new Game
            {
                Id = gameSession.Id.ToString(),
                Player1Id = p1.Id.ToString(),
                Player2Id = p2.Id.ToString(),
                CurrentPlayerId = p1.Id.ToString(),
                BoardState = "_________",
                Status = "Playing",
                WinnerId = string.Empty,
                Player1 = new Player
                {
                    Id = p1.Id.ToString(),
                    Username = p1.UserName
                },
                Player2 = new Player
                {
                    Id = p2.Id.ToString(),
                    Username = p2.UserName
                }
            };

            ActiveGames[gameSession.Id] = game;
            CurrentGameByUserId[p1.Id] = gameSession.Id;
            CurrentGameByUserId[p2.Id] = gameSession.Id;
            ActiveGameByLobbyId[lobby.Id] = gameSession.Id;

            var lobbyGroup = GetLobbyGroupName(lobby.Id);
            var gameGroup = GetGameGroupName(gameSession.Id);

            // jelenleg online játékosok betétele a game group-ba
            foreach (var kvp in PlayersByConnection)
            {
                var connPlayer = kvp.Value;
                if (connPlayer.Id == p1.Id.ToString() || connPlayer.Id == p2.Id.ToString())
                {
                    await Groups.AddToGroupAsync(kvp.Key, gameGroup);
                }
            }

            await Clients.Group(lobbyGroup).SendAsync(
                "GameStarted",
                gameSession.Id,
                p1.UserName,
                p2.UserName,
                game.BoardState,
                game.CurrentPlayerId);

            return gameSession.Id;
        }

        // -------------------------------------------------------
        // Spectator (néző mód)
        // -------------------------------------------------------

        public async Task SpectateGame(int gameSessionId)
        {
            var userId = GetCurrentUserId();

            var gameSession = await _db.GameSessions
                .Include(gs => gs.Participants)
                    .ThenInclude(p => p.UserAccount)
                .Include(gs => gs.Moves)
                .FirstOrDefaultAsync(gs => gs.Id == gameSessionId);

            if (gameSession == null)
                throw new HubException("Game not found.");

            var gameGroup = GetGameGroupName(gameSessionId);
            await Groups.AddToGroupAsync(Context.ConnectionId, gameGroup);

            if (!ActiveGames.TryGetValue(gameSessionId, out var game))
            {
                var participants = gameSession.Participants
                    .OrderBy(p => p.Id)
                    .ToList();

                var p1 = participants.ElementAtOrDefault(0);
                var p2 = participants.ElementAtOrDefault(1);

                var board = Enumerable.Repeat('_', 9).ToArray();
                var moves = gameSession.Moves
                    .OrderBy(m => m.MoveNumber)
                    .ToList();

                foreach (var mv in moves)
                {
                    var part = participants.FirstOrDefault(p => p.UserAccountId == mv.UserAccountId);
                    var symbol = part?.Symbol ?? '?';
                    var idx = mv.RowIndex * 3 + mv.ColumnIndex;
                    if (idx >= 0 && idx < 9)
                        board[idx] = symbol;
                }

                var status = gameSession.Status == "in_progress"
                    ? "Playing"
                    : gameSession.Status ?? "Finished";

                game = new Game
                {
                    Id = gameSession.Id.ToString(),
                    Player1Id = p1?.UserAccountId.ToString() ?? string.Empty,
                    Player2Id = p2?.UserAccountId.ToString() ?? string.Empty,
                    CurrentPlayerId = gameSession.Status == "in_progress"
                        ? (moves.LastOrDefault()?.UserAccountId.ToString()
                            ?? p1?.UserAccountId.ToString() ?? string.Empty)
                        : string.Empty,
                    BoardState = new string(board),
                    Status = status,
                    WinnerId = gameSession.WinnerUserAccountId?.ToString() ?? string.Empty,
                    Player1 = p1 == null ? null : new Player
                    {
                        Id = p1.UserAccountId.ToString(),
                        Username = p1.UserAccount.UserName
                    },
                    Player2 = p2 == null ? null : new Player
                    {
                        Id = p2.UserAccountId.ToString(),
                        Username = p2.UserAccount.UserName
                    }
                };

                ActiveGames[gameSessionId] = game;
            }

            // néző módban: forceViewer = true
            await SendGameStateToCaller(gameSessionId, userId, forceViewer: true);
        }

        // -------------------------------------------------------
        // Lépés
        // -------------------------------------------------------

        public async Task MakeMove(int gameSessionId, int row, int col)
        {
            var userId = GetCurrentUserId();
            var userIdStr = userId.ToString();

            if (!ActiveGames.TryGetValue(gameSessionId, out var game))
                throw new HubException("Game not found or not active.");

            if (!IsPlayerOfGame(game, userId))
                throw new HubException("You are not a player in this match.");

            if (game.Status != "Playing")
                throw new HubException("Game is not in progress.");

            if (game.CurrentPlayerId != userIdStr)
                throw new HubException("Not your turn.");

            if (row < 0 || row > 2 || col < 0 || col > 2)
                throw new HubException("Invalid move coordinates.");

            var index = row * 3 + col;
            if (index < 0 || index >= 9)
                throw new HubException("Invalid board index.");

            if (game.BoardState[index] != '_')
                throw new HubException("Cell already taken.");

            var symbol = game.Player1Id == userIdStr ? 'X' : 'O';

            var chars = game.BoardState.ToCharArray();
            chars[index] = symbol;
            game.BoardState = new string(chars);

            var moveNumber = await _db.GameMoves
                .Where(m => m.GameSessionId == gameSessionId)
                .CountAsync() + 1;

            var move = new GameMove
            {
                GameSessionId = gameSessionId,
                UserAccountId = userId,
                MoveNumber = moveNumber,
                RowIndex = (byte)row,
                ColumnIndex = (byte)col
            };

            _db.GameMoves.Add(move);

            var winnerSymbol = GetWinnerSymbol(chars);
            bool isDraw = !chars.Contains('_') && winnerSymbol == null;

            var gameEntity = await _db.GameSessions.FirstAsync(g => g.Id == gameSessionId);

            if (winnerSymbol != null)
            {
                game.Status = "Finished";
                game.WinnerId = userIdStr;
                game.CurrentPlayerId = string.Empty;

                gameEntity.Status = "finished";
                gameEntity.FinishedAt = DateTime.UtcNow;
                gameEntity.WinnerUserAccountId = userId;
            }
            else if (isDraw)
            {
                game.Status = "Finished";
                game.WinnerId = string.Empty;
                game.CurrentPlayerId = string.Empty;

                gameEntity.Status = "draw";
                gameEntity.FinishedAt = DateTime.UtcNow;
                gameEntity.WinnerUserAccountId = null;
            }
            else
            {
                game.CurrentPlayerId = game.CurrentPlayerId == game.Player1Id
                    ? game.Player2Id
                    : game.Player1Id;
            }

            if (game.Status == "Finished")
            {
                if (int.TryParse(game.Player1Id, out var p1Id))
                    CurrentGameByUserId.Remove(p1Id);
                if (int.TryParse(game.Player2Id, out var p2Id))
                    CurrentGameByUserId.Remove(p2Id);

                // lobby marad, rematch mehet ugyanebből a lobbyból
            }

            await _db.SaveChangesAsync();

            string winnerName = string.Empty;
            if (!string.IsNullOrEmpty(game.WinnerId))
            {
                if (game.Player1 != null && game.Player1.Id == game.WinnerId)
                    winnerName = game.Player1.Username;
                else if (game.Player2 != null && game.Player2.Id == game.WinnerId)
                    winnerName = game.Player2.Username;
            }

            var gameGroup = GetGameGroupName(gameSessionId);

            // FIGYELEM: itt kivettük a boardState paramétert, hogy 10 alatt maradjon az argumentumszám,
            // így nem fog CancellationToken-t váró overloadra menni.
            await Clients.Group(gameGroup).SendAsync(
                "MoveMade",
                gameSessionId,
                userId,
                symbol,
                row,
                col,
                moveNumber,
                game.Status,
                game.WinnerId,
                winnerName,
                game.CurrentPlayerId
            );
        }

        private static char? GetWinnerSymbol(char[] b)
        {
            int[][] lines =
            {
                new[] {0, 1, 2},
                new[] {3, 4, 5},
                new[] {6, 7, 8},
                new[] {0, 3, 6},
                new[] {1, 4, 7},
                new[] {2, 5, 8},
                new[] {0, 4, 8},
                new[] {2, 4, 6}
            };

            foreach (var line in lines)
            {
                var a = b[line[0]];
                var c = b[line[1]];
                var d = b[line[2]];

                if (a != '_' && a == c && c == d)
                    return a;
            }

            return null;
        }
    }
}
