using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TicTacToeWebApp.Data;
using TicTacToeWebApp.ViewModels;

namespace TicTacToeWebApp.Controllers
{
    [Authorize]
    public class ProfileController : Controller
    {
        private readonly TicTacToeDbContext _db;

        public ProfileController(TicTacToeDbContext db)
        {
            _db = db;
        }

        private int GetCurrentUserId()
        {
            var claim = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (claim == null)
                throw new InvalidOperationException("User is not authenticated.");

            return int.Parse(claim);
        }

        public async Task<IActionResult> Index()
        {
            var userId = GetCurrentUserId();

            var sessions = await _db.GameSessions
                .Include(gs => gs.Participants)
                    .ThenInclude(p => p.UserAccount)
                .Include(gs => gs.Moves)
                .Where(gs => gs.Participants.Any(p => p.UserAccountId == userId))
                .OrderByDescending(gs => gs.StartedAt)
                .ToListAsync();

            var items = new List<GameHistoryItemViewModel>();

            foreach (var gs in sessions)
            {
                var me = gs.Participants.First(p => p.UserAccountId == userId);
                var opponent = gs.Participants.FirstOrDefault(p => p.UserAccountId != userId);

                // Eredmény meghatározása
                string result;
                if (gs.WinnerUserAccountId == null || gs.Status == "draw")
                {
                    result = "Döntetlen";
                }
                else if (gs.WinnerUserAccountId == userId)
                {
                    result = "Nyertél";
                }
                else
                {
                    result = "Vesztettél";
                }

                // Végső tábla felépítése a lépésekből
                var board = Enumerable.Repeat('_', 9).ToArray();
                var movesOrdered = gs.Moves
                    .OrderBy(m => m.MoveNumber)
                    .ToList();

                foreach (var mv in movesOrdered)
                {
                    var part = gs.Participants.FirstOrDefault(p => p.UserAccountId == mv.UserAccountId);
                    var symbol = part?.Symbol ?? '?';
                    var index = mv.RowIndex * 3 + mv.ColumnIndex;
                    if (index >= 0 && index < 9)
                        board[index] = symbol;
                }

                var finalBoard = new string(board);

                items.Add(new GameHistoryItemViewModel
                {
                    GameSessionId = gs.Id,
                    StartedAt = gs.StartedAt,
                    FinishedAt = gs.FinishedAt,
                    OpponentName = opponent?.UserAccount?.UserName ?? "(nincs adat)",
                    Result = result,
                    FinalBoard = finalBoard,
                    MovesCount = movesOrdered.Count
                });
            }

            var model = new ProfileViewModel
            {
                UserName = User.Identity?.Name ?? string.Empty,
                Games = items
            };

            return View(model);
        }
    }
}

