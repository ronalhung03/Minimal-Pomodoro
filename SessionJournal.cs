using System;
using System.Collections.Generic;
using System.IO;

internal sealed class SessionJournal
{
    private const int FormatVersion = 1;
    private readonly string path;
    private readonly TimeZoneInfo zone;
    private Dictionary<DateTime, DailyFocus> days = new Dictionary<DateTime, DailyFocus>();
    private TomatoMood previousMood;
    private TimeSpan previousRemaining;
    private TimeSpan previousElapsed;
    private DateTime previousUtc;

    internal SessionJournal(string path, TimeZoneInfo zone)
    {
        this.path = path;
        this.zone = zone;
    }

    // The persisted anchor includes work already credited. Only credit time since that anchor.
    internal bool Restore(Countdown clock, TimeSpan elapsed, DateTime utc)
    {
        Read();
        bool wasRunning = previousMood == TomatoMood.Focus || previousMood == TomatoMood.Rest;
        TimeSpan downtime = wasRunning ? MaxZero(utc - previousUtc) : TimeSpan.Zero;
        TimeSpan remaining = MaxZero(previousRemaining - downtime);
        var mood = previousMood;
        bool expired = wasRunning && remaining == TimeSpan.Zero;

        if (mood == TomatoMood.Focus)
            CreditFocus(downtime, expired);
        if (expired)
            mood = mood == TomatoMood.Focus ? TomatoMood.Done : TomatoMood.RestDone;
        if (mood != TomatoMood.Ready)
            clock.Restore(mood, remaining, elapsed);

        Capture(clock, elapsed, utc);
        if (mood != TomatoMood.Ready)
            Save(utc);
        return expired;
    }

    internal void Checkpoint(Countdown clock, TimeSpan elapsed, DateTime utc)
    {
        if (previousMood == TomatoMood.Focus)
        {
            bool completed = clock.Mood == TomatoMood.Done;
            CreditFocus(completed ? previousRemaining : MaxZero(elapsed - previousElapsed), completed);
        }

        Capture(clock, elapsed, utc);
        Save(utc);
    }

    internal string Today(DateTime utc)
    {
        var date = TimeZoneInfo.ConvertTimeFromUtc(utc, zone).Date;
        DailyFocus day;
        days.TryGetValue(date, out day);
        return String.Format("Hôm nay · {0} phiên · {1} phút", day.Sessions, day.Ticks / TimeSpan.TicksPerMinute);
    }

    private void Capture(Countdown clock, TimeSpan elapsed, DateTime utc)
    {
        previousMood = clock.Mood;
        previousRemaining = clock.RemainingAt(elapsed);
        previousElapsed = elapsed;
        previousUtc = utc;
    }

    private void CreditFocus(TimeSpan elapsed, bool completed)
    {
        TimeSpan credited = elapsed < previousRemaining ? elapsed : previousRemaining;
        DateTime cursor = previousUtc;
        DateTime end = cursor + credited;
        while (cursor < end)
        {
            DateTime localDate = TimeZoneInfo.ConvertTimeFromUtc(cursor, zone).Date;
            DateTime midnight = localDate.AddDays(1);
            while (zone.IsInvalidTime(midnight))
                midnight = midnight.AddMinutes(1);
            DateTime nextDay = TimeZoneInfo.ConvertTimeToUtc(midnight, zone);
            DateTime segmentEnd = nextDay > cursor && nextDay < end ? nextDay : end;
            Add(localDate, (segmentEnd - cursor).Ticks, 0);
            cursor = segmentEnd;
        }

        if (completed)
            Add(TimeZoneInfo.ConvertTimeFromUtc(end, zone).Date, 0, 1);
    }

    private void Add(DateTime date, long ticks, int sessions)
    {
        DailyFocus day;
        days.TryGetValue(date, out day);
        day.Ticks += ticks;
        day.Sessions += sessions;
        days[date] = day;
    }

    private static TimeSpan MaxZero(TimeSpan value)
    {
        return value > TimeSpan.Zero ? value : TimeSpan.Zero;
    }

    internal void Import(Action<TomatoMood, TimeSpan, DateTime> anchor, Action<DateTime, long, int> day)
    {
        Read();
        if (previousUtc != default(DateTime))
            anchor(previousMood, previousRemaining, previousUtc);
        foreach (var pair in days)
            day(pair.Key, pair.Value.Ticks, pair.Value.Sessions);
    }

    private void Read()
    {
        try
        {
            using (var reader = new BinaryReader(File.OpenRead(path)))
            {
                if (reader.ReadInt32() != FormatVersion)
                    return;

                var mood = (TomatoMood)reader.ReadByte();
                long remaining = reader.ReadInt64();
                var utc = new DateTime(reader.ReadInt64(), DateTimeKind.Utc);
                int count = reader.ReadInt32();
                if (!Enum.IsDefined(typeof(TomatoMood), mood) ||
                    remaining < 0 || remaining > TimeSpan.FromMinutes(99).Ticks ||
                    utc.Year < 2000 || utc.Year > 9998 || count < 0 || count > 32)
                    return;

                var loaded = new Dictionary<DateTime, DailyFocus>();
                for (int i = 0; i < count; i++)
                {
                    var date = new DateTime(reader.ReadInt64()).Date;
                    long ticks = reader.ReadInt64();
                    int sessions = reader.ReadInt32();
                    if (ticks < 0 || ticks > TimeSpan.FromDays(2).Ticks ||
                        sessions < 0 || sessions > 2880 || loaded.ContainsKey(date))
                        return;

                    loaded.Add(date, new DailyFocus { Ticks = ticks, Sessions = sessions });
                }
                if (reader.BaseStream.Position != reader.BaseStream.Length)
                    return;

                days = loaded;
                previousMood = mood;
                previousRemaining = TimeSpan.FromTicks(remaining);
                previousUtc = utc;
            }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        catch (ArgumentException) { }
    }

    private void Save(DateTime utc)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            DateTime first = TimeZoneInfo.ConvertTimeFromUtc(utc, zone).Date.AddDays(-7);
            var expired = new List<DateTime>();
            foreach (DateTime date in days.Keys)
                if (date < first)
                    expired.Add(date);
            foreach (DateTime date in expired)
                days.Remove(date);

            string temporary = path + ".tmp";
            using (var file = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
            using (var writer = new BinaryWriter(file))
            {
                writer.Write(FormatVersion);
                writer.Write((byte)previousMood);
                writer.Write(previousRemaining.Ticks);
                writer.Write(previousUtc.Ticks);
                writer.Write(days.Count);
                foreach (var pair in days)
                {
                    writer.Write(pair.Key.Ticks);
                    writer.Write(pair.Value.Ticks);
                    writer.Write(pair.Value.Sessions);
                }
                writer.Flush();
                file.Flush(true);
            }
            if (File.Exists(path))
                File.Replace(temporary, path, null);
            else
                File.Move(temporary, path);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private struct DailyFocus
    {
        internal long Ticks;
        internal int Sessions;
    }

    internal static void Verify()
    {
        var directory = Path.Combine(Path.GetTempPath(), "minimal-pomodoro-test-" + Guid.NewGuid().ToString("N"));
        var path = Path.Combine(directory, "session.bin");
        var zero = TimeSpan.Zero;
        var start = new DateTime(2026, 12, 12, 23, 58, 0, DateTimeKind.Utc);
        try
        {
            var clock = new Countdown(5);
            var journal = new SessionJournal(path, TimeZoneInfo.Utc);
            journal.Restore(clock, zero, start);
            clock.Toggle(zero);
            journal.Checkpoint(clock, zero, start);
            var next = start.AddMinutes(4);
            journal = new SessionJournal(path, TimeZoneInfo.Utc);
            clock = new Countdown(5);
            if (journal.Restore(clock, zero, next) || clock.Mood != TomatoMood.Focus ||
                clock.Seconds(zero) != 60 || journal.Today(start) != "Hôm nay · 0 phiên · 2 phút" ||
                journal.Today(next) != "Hôm nay · 0 phiên · 2 phút")
                Environment.Exit(31);

            journal = new SessionJournal(path, TimeZoneInfo.Utc);
            clock = new Countdown(5);
            if (!journal.Restore(clock, zero, next.AddHours(1)) || clock.Mood != TomatoMood.Done ||
                journal.Today(next) != "Hôm nay · 1 phiên · 3 phút")
                Environment.Exit(32);

            journal = new SessionJournal(path, TimeZoneInfo.Utc);
            if (journal.Restore(clock, zero, next.AddHours(2)) ||
                journal.Today(next) != "Hôm nay · 1 phiên · 3 phút")
                Environment.Exit(33);

            clock.StartBreak(5, zero);
            journal.Checkpoint(clock, zero, next.AddHours(2));
            clock.Toggle(TimeSpan.FromMinutes(1));
            journal.Checkpoint(clock, TimeSpan.FromMinutes(1), next.AddHours(2).AddMinutes(1));
            journal = new SessionJournal(path, TimeZoneInfo.Utc);
            clock = new Countdown(5);
            if (journal.Restore(clock, zero, next.AddHours(3)) || clock.Mood != TomatoMood.RestPaused ||
                clock.Seconds(zero) != 240 || journal.Today(next) != "Hôm nay · 1 phiên · 3 phút")
                Environment.Exit(34);

            clock.Reset();
            clock.Toggle(zero);
            journal.Checkpoint(clock, zero, next.AddHours(3));
            clock.Toggle(TimeSpan.FromMinutes(1));
            journal.Checkpoint(clock, TimeSpan.FromMinutes(1), next.AddHours(3).AddMinutes(1));
            journal = new SessionJournal(path, TimeZoneInfo.Utc);
            clock = new Countdown(5);
            if (journal.Restore(clock, zero, next.AddHours(4)) || clock.Mood != TomatoMood.Paused ||
                clock.Seconds(zero) != 240 || journal.Today(next) != "Hôm nay · 1 phiên · 4 phút")
                Environment.Exit(35);

            clock.Reset();
            clock.Toggle(zero);
            journal.Checkpoint(clock, zero, next.AddHours(4));
            clock.Advance(TimeSpan.FromMinutes(5));
            journal.Checkpoint(clock, TimeSpan.FromMinutes(5), next.AddHours(4).AddMinutes(5));
            clock.StartBreak(5, TimeSpan.FromMinutes(5));
            journal.Checkpoint(clock, TimeSpan.FromMinutes(5), next.AddHours(4).AddMinutes(5));
            journal = new SessionJournal(path, TimeZoneInfo.Utc);
            clock = new Countdown(5);
            if (!journal.Restore(clock, zero, next.AddHours(5)) || clock.Mood != TomatoMood.RestDone ||
                journal.Today(next) != "Hôm nay · 2 phiên · 9 phút")
                Environment.Exit(37);

            File.WriteAllText(path, "invalid snapshot");
            clock = new Countdown(25);
            journal = new SessionJournal(path, TimeZoneInfo.Utc);
            if (journal.Restore(clock, zero, next) || clock.Mood != TomatoMood.Ready || clock.Seconds(zero) != 1500)
                Environment.Exit(36);
        }
        finally
        {
            if (File.Exists(path))
                File.Delete(path);
            if (File.Exists(path + ".tmp"))
                File.Delete(path + ".tmp");
            if (Directory.Exists(directory))
                Directory.Delete(directory);
        }
    }
}


