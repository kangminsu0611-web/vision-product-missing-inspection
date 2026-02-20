using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Vision_Client.Models;
using Vision_Client.Models.Domain;

namespace Vision_Client.ViewModels.Statistics
{
    public interface IStatisticsManager
    {
        bool IsTodayMode { get; set; }
        bool IsTotalMode { get; set; }
        int ModelId { get; set; }
        int OkCount { get; }
        int NgCount { get; }
        int TotalCount { get; }
        ObservableCollection<RoiStatsItem> RoiStatsItems { get; }

        Task LoadStatisticsAsync();
        Task LoadRoiListAsync(Recipe recipe);
    }
}
