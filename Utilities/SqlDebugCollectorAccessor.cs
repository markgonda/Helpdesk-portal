namespace PublicTicketSystem.Utilities
{
    // Simple accessor for a per-request collector stored in AsyncLocal
    public static class SqlDebugCollectorAccessor
    {
        private static readonly System.Threading.AsyncLocal<SqlDebugCollector?> _current = new();

        public static SqlDebugCollector? Current
        {
            get => _current.Value;
            set => _current.Value = value;
        }
    }
}
