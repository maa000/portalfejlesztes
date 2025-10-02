using Microsoft.AspNetCore.SignalR;
using TicTacToeWebApp.Models;

namespace TicTacToeWebApp.Hubs
{
    public class GameHub : Hub
    {
        private static List<Player> _players = new();
        private static List<Game> _games = new();

        public async Task RegisterPlayer(string username)
        {
            var player = new Player
            {
                Username = username,
                ConnectionId = Context.ConnectionId
            };
            _players.Add(player);

            await Clients.Caller.SendAsync("PlayerRegistered", player);
            await RefreshAvailableGames();
        }

        public async Task CreateGame()
        {
            var player = _players.FirstOrDefault(p => p.ConnectionId == Context.ConnectionId);
            if (player != null)
            {
                var game = new Game
                {
                    Player1Id = player.Id,
                    CurrentPlayerId = player.Id,
                    Status = "Waiting"
                };
                _games.Add(game);

                await Groups.AddToGroupAsync(Context.ConnectionId, game.Id);

                
                await Clients.Caller.SendAsync("GameCreated", new
                {
                    Id = game.Id,
                    Player1Id = game.Player1Id,
                    Player2Id = game.Player2Id,
                    CurrentPlayerId = game.CurrentPlayerId,
                    BoardState = game.BoardState,
                    Status = game.Status
                });

                await RefreshAvailableGames();
            }
        }

        public async Task JoinGame(string gameId)
        {
            var game = _games.FirstOrDefault(g => g.Id == gameId);
            var player = _players.FirstOrDefault(p => p.ConnectionId == Context.ConnectionId);

            if (game != null && player != null && game.Status == "Waiting")
            {
                if (string.IsNullOrEmpty(game.Player2Id) && game.Player1Id != player.Id)
                {
                    game.Player2Id = player.Id;
                    game.Status = "Playing";

                    await Groups.AddToGroupAsync(Context.ConnectionId, game.Id);

                    // Create the data object
                    var gameData = new
                    {
                        Id = game.Id,
                        Player1Id = game.Player1Id,
                        Player2Id = game.Player2Id,
                        CurrentPlayerId = game.CurrentPlayerId,
                        BoardState = game.BoardState,
                        Status = game.Status
                    };

                    // Debug
                    Console.WriteLine("SENDING GAME DATA:");
                    Console.WriteLine($"Player1Id: {gameData.Player1Id}");
                    Console.WriteLine($"Player2Id: {gameData.Player2Id}");

                    await Clients.Group(game.Id).SendAsync("GameStarted", gameData);
                    await RefreshAvailableGames();
                }
            }
        }
        public async Task MakeMove(string gameId, int position)
        {
            var game = _games.FirstOrDefault(g => g.Id == gameId);
            var player = _players.FirstOrDefault(p => p.ConnectionId == Context.ConnectionId);

            Console.WriteLine($"=== MAKE MOVE DEBUG ===");
            Console.WriteLine($"Game: {game?.Id}, Status: {game?.Status}");
            Console.WriteLine($"Player: {player?.Username}, ID: {player?.Id}");
            Console.WriteLine($"Game Player1: {game?.Player1Id}, Player2: {game?.Player2Id}");
            Console.WriteLine($"Current Turn: {game?.CurrentPlayerId}");

            if (game == null || player == null || game.Status != "Playing")
            {
                Console.WriteLine("BLOCKED: Game not found, player not found, or wrong status");
                return;
            }

            bool isPlayer1 = game.Player1Id == player.Id;
            bool isPlayer2 = game.Player2Id == player.Id;

            Console.WriteLine($"Player in game: P1={isPlayer1}, P2={isPlayer2}");

            if (!isPlayer1 && !isPlayer2)
            {
                Console.WriteLine("BLOCKED: Player not in this game");
                return;
            }

            if (game.CurrentPlayerId != player.Id)
            {
                Console.WriteLine($"BLOCKED: Not player's turn. Expected: {game.CurrentPlayerId}, Actual: {player.Id}");
                return;
            }

            // Check if position is valid and empty
            if (position < 0 || position > 8 || game.BoardState[position] != '_')
                return;

            // Make the move 
            var boardArray = game.BoardState.ToCharArray();
            var symbol = isPlayer1 ? 'X' : 'O'; // Player1 = X, Player2 = O
            boardArray[position] = symbol;
            game.BoardState = new string(boardArray);

            Console.WriteLine($"Move made: {symbol} at position {position}");

            // Check for winner
            var winner = CheckWinner(game.BoardState);
            if (winner != null)
            {
                Console.WriteLine($"WINNER DETECTED: {winner}");
                game.Status = "Finished";
                game.WinnerId = winner == 'X' ? game.Player1Id : game.Player2Id;

                Console.WriteLine($"Sending GameWon - WinnerId: {game.WinnerId}, Board: {game.BoardState}");

                await Clients.Group(game.Id).SendAsync("GameWon", new
                {
                    Winner = game.WinnerId,
                    Board = game.BoardState,
                    WinningSymbol = winner
                });
                return;
            }


            // Check for draw
            if (!game.BoardState.Contains('_'))
            {
                game.Status = "Finished";
                await Clients.Group(game.Id).SendAsync("GameDraw", game.BoardState);
                return;
            }

            // Switch turns
            game.CurrentPlayerId = game.CurrentPlayerId == game.Player1Id ? game.Player2Id : game.Player1Id;

            // Update all players in the game
            await Clients.Group(game.Id).SendAsync("MoveMade", new
            {
                Position = position,
                Symbol = symbol,
                CurrentPlayerId = game.CurrentPlayerId,
                BoardState = game.BoardState
            });
        }

        public async Task<List<Game>> GetAvailableGames()
        {
            return _games.Where(g => g.Status == "Waiting").ToList();
        }

        public async Task RefreshAvailableGames()
        {
            var availableGames = _games.Where(g => g.Status == "Waiting").ToList();
            await Clients.All.SendAsync("AvailableGamesUpdated", availableGames);
        }

        public async Task SendMessage(string user, string message)
        {
            await Clients.All.SendAsync("ReceiveMessage", user, message);
        }

        private char? CheckWinner(string board)
        {
            Console.WriteLine("=== CHECKING WINNER ===");
            Console.WriteLine($"Board: {board}");

            var lines = new[]
            {
            new[] { 0, 1, 2 }, new[] { 3, 4, 5 }, new[] { 6, 7, 8 }, // rows
            new[] { 0, 3, 6 }, new[] { 1, 4, 7 }, new[] { 2, 5, 8 }, // columns
            new[] { 0, 4, 8 }, new[] { 2, 4, 6 } // diagonals
             };

            foreach (var line in lines)
            {
                Console.WriteLine($"Checking line: {line[0]},{line[1]},{line[2]} = {board[line[0]]},{board[line[1]]},{board[line[2]]}");

                if (board[line[0]] != '_' &&
                    board[line[0]] == board[line[1]] &&
                    board[line[1]] == board[line[2]])
                {
                    Console.WriteLine($"WINNER FOUND: {board[line[0]]} at positions {line[0]},{line[1]},{line[2]}");
                    return board[line[0]];
                }
            }

            Console.WriteLine("No winner found");
            return null;
        }
    }
}