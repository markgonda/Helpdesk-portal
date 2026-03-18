using System.Text;

namespace PublicTicketSystem.Utilities
{
    public sealed class SqlDebugCollector
    {
        private readonly StringBuilder _sb = new();

        public void Add(string line)
        {
            if (string.IsNullOrWhiteSpace(line)) return;
            _sb.AppendLine(line);
        }

        public override string ToString() => _sb.ToString();

        public void Clear() => _sb.Clear();
    }
}
