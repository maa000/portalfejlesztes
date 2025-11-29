using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TicTacToeWebApp.Data;
using TicTacToeWebApp.Models;

public class LobbyController : Controller
{
    private readonly TicTacToeDbContext _db;

    public LobbyController(TicTacToeDbContext db)
    {
        _db = db;
    }

    public async Task<IActionResult> Index()
    {
        var lobbies = await _db.Lobbies
            .Select(l => new LobbyListItemViewModel
            {
                Id = l.Id,
                Name = l.Name,
                Status = l.Status,
                MaxPlayers = l.MaxPlayers,
                CreatedAt = l.CreatedAt
            })
            .ToListAsync();

        return View(lobbies);
    }
}
