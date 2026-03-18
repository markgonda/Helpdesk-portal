namespace PublicTicketSystem.Models
{
    public record ReportItem
    {
        public string Id { get; init; }
        public string Title { get; init; }
        public string Category { get; init; }
        public bool IsDefault { get; init; }
        public int? MetricA { get; init; }
        public int? MetricB { get; init; }

        public ReportItem(string id, string title, string category, bool isDefault = false, int? metricA = null, int? metricB = null)
        {
            Id = id; Title = title; Category = category; IsDefault = isDefault; MetricA = metricA; MetricB = metricB;
        }
    }
}
