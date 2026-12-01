using Npgsql;
using NpgsqlTypes;

namespace Salon.Common;

public static class TimeWindows
{
    /// <summary>
    /// The time windows as one PostgreSQL tstzmultirange parameter, for the query
    /// <c>tstzrange(start_at, end_at, '[)') &amp;&amp; @windows</c>. That condition can use a GiST index on
    /// (staff_id, tstzrange(start_at, end_at, '[)')), which bounds both ends of the time range. A btree on
    /// (staff_id, start_at) bounds only the end, so it reads the whole earlier history of each staff member.
    /// </summary>
    public static NpgsqlParameter ToMultirangeParameter(IEnumerable<Interval> windows) =>
        new()
        {
            NpgsqlDbType = NpgsqlDbType.TimestampTzMultirange,
            Value = windows.Select(w => new NpgsqlRange<DateTime>(w.Start, true, w.End, false)).ToArray(),
        };
}
