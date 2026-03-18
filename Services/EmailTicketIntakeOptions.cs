namespace PublicTicketSystem.Services
{
    public sealed class EmailTicketIntakeOptions
    {
        public bool Enabled { get; set; }
        public string ApiKey { get; set; } = string.Empty;
        public int DefaultProjectId { get; set; }
        public string AllowedSenderDomain { get; set; } = string.Empty;
    }
}
