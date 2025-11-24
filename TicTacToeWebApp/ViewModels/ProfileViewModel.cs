using System.Collections.Generic;

namespace TicTacToeWebApp.ViewModels
{
    public class ProfileViewModel
    {
        public string UserName { get; set; } = string.Empty;
        public IList<GameHistoryItemViewModel> Games { get; set; } = new List<GameHistoryItemViewModel>();
    }
}

