namespace PublicTicketSystem.Models.ViewModels
{
    public sealed class AnalyticsDashboardViewModel
    {
        public int TotalTickets { get; set; }
        public int OpenTickets { get; set; }
        public int ResolvedTickets { get; set; }
        public int TotalArticles { get; set; }
        public int TicketsCreatedLast30Days { get; set; }
        public double ResolutionRatePercent { get; set; }
        public double AvgHoursToResolve { get; set; }
        public List<string> TrendLabels { get; set; } = new();
        public List<int> CreatedTrend { get; set; } = new();
        public List<int> ResolvedTrend { get; set; } = new();
        public List<string> PriorityLabels { get; set; } = new();
        public List<int> PriorityCounts { get; set; } = new();
        public List<string> StatusLabels { get; set; } = new();
        public List<int> StatusCounts { get; set; } = new();
        public List<string> CategoryLabels { get; set; } = new();
        public List<int> CategoryCounts { get; set; } = new();
    }
}
