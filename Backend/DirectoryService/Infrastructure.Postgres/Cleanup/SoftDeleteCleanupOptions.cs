namespace Infrastructure.Postgres.Cleanup
{
    public class SoftDeleteCleanupOptions
    {
        public const string SECTION = "SoftDeleteCleanup";

        public bool Enabled { get; init; } = true;
        public TimeSpan Interval { get; init; } = TimeSpan.FromHours(1);
        public TimeSpan RetentionPeriod { get; init; } = TimeSpan.FromDays(30);
        public int BatchSize { get; init; } = 500;
    }
}
