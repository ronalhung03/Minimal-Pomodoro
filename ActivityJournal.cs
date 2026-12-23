using System;
using System.Collections.Generic;
using System.IO;

internal sealed class ActivityJournal
{
    private const byte DeleteDayRowKind = 6;
    // Timer sessions have their own sequential counter, including the running session.
    private long lastManualSession = 1L << 60;
    private readonly string path;
    private readonly TimeZoneInfo zone;
    private readonly SortedList<DateTime, int> goals = new SortedList<DateTime, int>();
    private readonly Dictionary<DateTime, DayActivity> days = new Dictionary<DateTime, DayActivity>();
    private readonly HashSet<DateTime> skipped = new HashSet<DateTime>();
    private readonly List<Entry> pending = new List<Entry>();
    private long offset;
    private long session, lastTimerSession, interruptedSession;
    private TimeSpan interruptedRemaining;
    private TomatoMood mood;
    private DateTime anchor;
    private TimeSpan remaining;
    private TimeSpan elapsed;
    private readonly DayActivity emptyDay = new DayActivity();
    private readonly Dictionary<DateTime, Entry> liveDays = new Dictionary<DateTime, Entry>();
    private TimeSpan liveAmount = TimeSpan.MinValue;
    internal long Revision { get; private set; }

    internal ActivityJournal(string path, TimeZoneInfo zone)
    {
        this.path = path;
        this.zone = zone;
    }

    internal DateTime Local(DateTime utc) { return TimeZoneInfo.ConvertTimeFromUtc(utc, zone); }

    internal bool Restore(Countdown clock, TimeSpan now, DateTime utc)
    {
        Read();
        if (offset == 0)
        {
            var legacy = new SessionJournal(Path.Combine(Path.GetDirectoryName(path), "session.bin"), zone);
            legacy.Import(delegate(TomatoMood old, TimeSpan left, DateTime at)
            {
                mood = old;
                remaining = left;
                anchor = at;
                if (mood == TomatoMood.Focus || mood == TomatoMood.Paused ||
                    mood == TomatoMood.Rest || mood == TomatoMood.RestPaused)
                    session = lastTimerSession = 1;
            }, delegate(DateTime date, long ticks, int count)
            {
                Add(new Entry { Kind = 3, Date = date, Start = date, Ticks = ticks, Value = count }, true);
            });
        }

        bool running = mood == TomatoMood.Focus || mood == TomatoMood.Rest;
        TimeSpan downtime = running && utc > anchor ? utc - anchor : TimeSpan.Zero;
        bool expired = running && downtime >= remaining;
        TimeSpan suspended = interruptedRemaining;
        bool returnToFocus = expired && mood == TomatoMood.Rest && suspended > TimeSpan.Zero;
        var next = returnToFocus ? TomatoMood.Paused :
            expired ? (mood == TomatoMood.Focus ? TomatoMood.Done : TomatoMood.RestDone) : mood;
        Record(downtime, next);
        if (next != TomatoMood.Ready)
            clock.Restore(next, returnToFocus ? suspended :
                downtime < remaining ? remaining - downtime : TimeSpan.Zero, now, interruptedRemaining);
        Capture(clock, now, utc);
        if (next != TomatoMood.Ready || pending.Count != 0)
            Save();
        return expired;
    }

    internal void Checkpoint(Countdown clock, TimeSpan now, DateTime utc)
    {
        Record(now - elapsed, clock.Mood, clock.InterruptedFocus);
        Capture(clock, now, utc);
        Save();
    }

    private void Record(TimeSpan amount, TomatoMood next, TimeSpan focusToPreserve = default(TimeSpan))
    {
        bool focus = mood == TomatoMood.Focus || mood == TomatoMood.Paused;
        bool rest = mood == TomatoMood.Rest || mood == TomatoMood.RestPaused;
        bool running = mood == TomatoMood.Focus || mood == TomatoMood.Rest;
        bool interrupting = focus && next == TomatoMood.Rest && focusToPreserve > TimeSpan.Zero;
        bool returning = rest && interruptedSession != 0 &&
            (next == TomatoMood.Paused || next == TomatoMood.Focus);
        bool complete = (focus && next == TomatoMood.Done) ||
            (rest && next == TomatoMood.RestDone) || (returning && running && amount >= remaining);
        bool finished = focus ? next != TomatoMood.Focus && next != TomatoMood.Paused :
            rest && next != TomatoMood.Rest && next != TomatoMood.RestPaused;

        if (amount < TimeSpan.Zero || !running)
            amount = TimeSpan.Zero;
        if (amount > remaining || (running && focus && complete))
            amount = remaining;

        DateTime end = anchor + amount;
        if (running)
        {
            WalkDays(anchor, end, delegate(DateTime date, DateTime from, DateTime to)
            {
                Add(new Entry { Kind = (byte)(rest ? 2 : 1), Date = date, Start = from,
                    Ticks = (to - from).Ticks, Session = session }, true);
            });
        }

        if (finished && !interrupting)
        {
            // Breaks ended manually count as a break taken. Interrupted focus contributes time only.
            int result = complete ? (rest && remaining > amount ? 2 : 1) : 2;
            Add(new Entry { Kind = (byte)(rest ? 2 : 1), Date = Local(end).Date,
                Start = end, Session = session, Value = result }, true);
        }

        if (interrupting)
            WriteInterruptedFocus(end, session, focusToPreserve);

        if (returning)
        {
            session = interruptedSession;
            WriteInterruptedFocus(end, 0, TimeSpan.Zero);
        }
        else if ((!focus && next == TomatoMood.Focus) || (!rest && next == TomatoMood.Rest))
            session = ++lastTimerSession;
    }

    private void WriteInterruptedFocus(DateTime at, long id, TimeSpan left)
    {
        // Value 0 is ignored by older readers of the existing journal format.
        Add(new Entry { Kind = DeleteDayRowKind, Date = Local(at).Date, Start = at,
            Session = id, Ticks = left.Ticks }, true);
    }

    private void WalkDays(DateTime from, DateTime end, Action<DateTime, DateTime, DateTime> segment)
    {
        while (from < end)
        {
            DateTime date = Local(from).Date;
            DateTime midnight = DateTime.SpecifyKind(date.AddDays(1), DateTimeKind.Unspecified);
            while (zone.IsInvalidTime(midnight))
                midnight = midnight.AddMinutes(1);
            DateTime next = TimeZoneInfo.ConvertTimeToUtc(midnight, zone);
            DateTime stop = next > from && next < end ? next : end;
            segment(date, from, stop);
            from = stop;
        }
    }

    private void Capture(Countdown clock, TimeSpan now, DateTime utc)
    {
        mood = clock.Mood;
        anchor = utc;
        remaining = clock.RemainingAt(now);
        elapsed = now;
        liveAmount = TimeSpan.MinValue;
        Revision++;
    }

    internal int Goal(DateTime date)
    {
        // Find the last effective goal on or before the requested day.
        var keys = goals.Keys;
        DateTime day = date.Date;
        int low = 0;
        int high = keys.Count - 1;
        while (low <= high)
        {
            int middle = low + (high - low) / 2;
            if (keys[middle] <= day)
                low = middle + 1;
            else
                high = middle - 1;
        }
        return high >= 0 ? goals.Values[high] : GoalTimeInput.DefaultMinutes;
    }

    internal long LiveSlice(TimeSpan now)
    {
        return ActiveAmount(now).Ticks / (15 * TimeSpan.TicksPerSecond);
    }

    private TimeSpan ActiveAmount(TimeSpan now)
    {
        if (mood != TomatoMood.Focus && mood != TomatoMood.Rest)
            return TimeSpan.Zero;
        return TimeSpan.FromTicks(Math.Max(0, Math.Min(remaining.Ticks, (now - elapsed).Ticks)));
    }

    private void UpdateLiveDays(TimeSpan now)
    {
        TimeSpan amount = ActiveAmount(now);
        if (amount == liveAmount)
            return;

        liveAmount = amount;
        liveDays.Clear();
        if (amount <= TimeSpan.Zero)
            return;

        WalkDays(anchor, anchor + amount, delegate(DateTime date, DateTime from, DateTime to)
        {
            liveDays[date] = new Entry
            {
                Kind = (byte)(mood == TomatoMood.Rest ? 2 : 1), Date = date, Start = from,
                Ticks = (to - from).Ticks, Session = session
            };
        });
    }


    internal bool SetGoal(DateTime date, int minutes)
    {
        if (minutes < 1 || minutes > GoalTimeInput.MaxMinutes)
            return false;

        Add(new Entry { Kind = 4, Date = date.Date, Start = date.Date, Value = minutes }, true);
        return Save();
    }

    internal bool ShouldAskForGoal(DateTime date)
    {
        return !goals.ContainsKey(date.Date) && !skipped.Contains(date.Date);
    }

    internal void SkipGoal(DateTime date)
    {
        Add(new Entry { Kind = 5, Date = date.Date, Start = date.Date }, true);
        Save();
    }


    internal DayActivity GetDay(DateTime date, TimeSpan now, bool details)
    {
        DateTime key = date.Date;
        UpdateLiveDays(now);
        DayActivity stored;
        days.TryGetValue(key, out stored);
        Entry running;
        bool hasLive = liveDays.TryGetValue(key, out running);
        // Summary callers only read totals. Reuse saved data when there is no live overlay.
        if (!details && !hasLive)
            return stored ?? emptyDay;

        var day = new DayActivity();
        if (stored != null)
        {
            day.FocusTicks = stored.FocusTicks;
            day.RestTicks = stored.RestTicks;
            day.FocusCount = stored.FocusCount;
            day.RestCount = stored.RestCount;
            if (details)
                day.Entries.AddRange(stored.Entries);
        }
        if (hasLive)
            day.Apply(running, details);
        return day;
    }

    internal bool CanDeleteDayRow(bool imported, long id)
    {
        return imported || id != interruptedSession && (id != session ||
            (mood != TomatoMood.Focus && mood != TomatoMood.Paused &&
             mood != TomatoMood.Rest && mood != TomatoMood.RestPaused));
    }

    internal bool DeleteDayRow(DateTime date, byte kind, long id)
    {
        if (kind < 1 || kind > 3 || !CanDeleteDayRow(kind == 3, id) ||
            !HasDayRow(date, kind, id))
            return false;

        return SaveDayChanges(RemoveEntry(date, kind, id));
    }

    internal bool TryGetSessionStart(DateTime date, TimeSpan start, TimeSpan duration,
        DateTime utcNow, out DateTime utcStart)
    {
        utcStart = default(DateTime);
        if (date.Year < 2000 || date.Year > 9998 || start < TimeSpan.Zero ||
            start >= TimeSpan.FromDays(1) || duration <= TimeSpan.Zero || duration > TimeSpan.FromDays(1))
            return false;

        DateTime wallTime = DateTime.SpecifyKind(date.Date + start, DateTimeKind.Unspecified);
        if (zone.IsInvalidTime(wallTime))
            return false;
        utcStart = TimeZoneInfo.ConvertTimeToUtc(wallTime, zone);
        DateTime end = utcStart + duration;
        return end <= utcNow && Local(end.AddTicks(-1)).Date == date.Date;
    }

    internal bool SaveDaySession(DateTime date, byte kind, long? existingId,
        DateTime utcStart, TimeSpan duration, DateTime utcNow)
    {
        if (kind != 1 && kind != 2)
            return false;
        DateTime checkedStart;
        if (!TryGetSessionStart(date, Local(utcStart).TimeOfDay, duration, utcNow, out checkedStart) ||
            checkedStart != utcStart)
            return false;

        var entry = new Entry { Kind = kind, Date = date.Date, Start = utcStart,
            Ticks = duration.Ticks, Session = lastManualSession + 1, Value = 1 };
        if (!existingId.HasValue)
            return SaveDayChanges(entry);

        long id = existingId.Value;
        if (!CanDeleteDayRow(false, id) || !HasDayRow(date, kind, id))
            return false;

        entry.Session = id;
        entry.Value = days[date.Date].Entries.FindLast(item =>
            item.Kind == kind && item.Session == id && item.Value > 0).Value;
        return SaveDayChanges(RemoveEntry(date, kind, id), entry);
    }

    private bool HasDayRow(DateTime date, byte kind, long id)
    {
        DayActivity day;
        return days.TryGetValue(date.Date, out day) &&
            day.Entries.Exists(entry => entry.Kind == kind && entry.Session == id);
    }

    private static Entry RemoveEntry(DateTime date, byte kind, long id)
    {
        return new Entry { Kind = DeleteDayRowKind, Date = date.Date,
            Start = date.Date, Session = id, Value = kind };
    }

    private bool SaveDayChanges(params Entry[] changes)
    {
        // Persist the whole edit in one journal block before changing in-memory totals.
        int start = pending.Count;
        pending.AddRange(changes);
        if (!Save())
        {
            pending.RemoveRange(start, changes.Length);
            return false;
        }
        foreach (var entry in changes)
            Add(entry, false);
        return true;
    }

    internal List<RankedFocus> RankFocus(DateTime from, DateTime to, TimeSpan now)
    {
        var sessions = new Dictionary<long, RankedFocus>();
        for (DateTime date = from.Date; date < to.Date; date = date.AddDays(1))
        {
            foreach (var entry in GetDay(date, now, true).Entries)
            {
                if (entry.Kind != 1 || entry.Ticks == 0)
                    continue;

                RankedFocus focus;
                if (!sessions.TryGetValue(entry.Session, out focus))
                    sessions.Add(entry.Session, focus = new RankedFocus { Start = entry.Start });
                focus.Ticks += entry.Ticks;
                if (entry.Start < focus.Start)
                    focus.Start = entry.Start;
            }
        }

        var ranked = new List<RankedFocus>(sessions.Values);
        ranked.Sort(delegate(RankedFocus left, RankedFocus right)
        {
            int order = right.Ticks.CompareTo(left.Ticks);
            return order != 0 ? order : left.Start.CompareTo(right.Start);
        });
        if (ranked.Count > 5)
            ranked.RemoveRange(5, ranked.Count - 5);
        return ranked;
    }

    internal List<RankedDay> RankDays(DateTime from, DateTime to, TimeSpan now)
    {
        var ranked = new List<RankedDay>();
        for (DateTime date = from.Date; date < to.Date; date = date.AddDays(1))
        {
            long focus = GetDay(date, now, false).FocusTicks;
            if (focus > 0)
                ranked.Add(new RankedDay { Date = date, Ticks = focus });
        }

        ranked.Sort(delegate(RankedDay left, RankedDay right)
        {
            int order = right.Ticks.CompareTo(left.Ticks);
            return order != 0 ? order : left.Date.CompareTo(right.Date);
        });
        if (ranked.Count > 5)
            ranked.RemoveRange(5, ranked.Count - 5);
        return ranked;
    }

    internal sealed class RankedFocus
    {
        internal DateTime Start;
        internal long Ticks;
    }

    internal sealed class RankedDay
    {
        internal DateTime Date;
        internal long Ticks;
    }


    private void Add(Entry entry, bool write)
    {
        lastManualSession = Math.Max(lastManualSession, entry.Session);
        if (entry.Session < (1L << 60))
            lastTimerSession = Math.Max(lastTimerSession, entry.Session);
        Revision++;
        if (entry.Kind == 4)
        {
            if (entry.Value > 0)
                goals[entry.Date] = entry.Value;
            else
                goals.Remove(entry.Date);
        }
        else if (entry.Kind == 5)
            skipped.Add(entry.Date);
        else if (entry.Kind == DeleteDayRowKind)
        {
            DayActivity day;
            if (entry.Value == 0)
            {
                interruptedSession = entry.Session;
                interruptedRemaining = TimeSpan.FromTicks(entry.Ticks);
            }
            else if (entry.Value >= 1 && entry.Value <= 3 && days.TryGetValue(entry.Date, out day))
                day.RemoveRow((byte)entry.Value, entry.Session);
        }
        else
        {
            DayActivity day;
            if (!days.TryGetValue(entry.Date, out day))
            {
                day = new DayActivity();
                days.Add(entry.Date, day);
            }
            day.Apply(entry, true);
        }
        if (write)
            pending.Add(entry);
    }

    private bool Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            using (var data = new MemoryStream())
            using (var body = new BinaryWriter(data))
            {
                body.Write((byte)mood);
                body.Write(anchor.Ticks);
                body.Write(remaining.Ticks);
                body.Write(session);
                body.Write(pending.Count);
                foreach (var entry in pending)
                    entry.Write(body);
                body.Flush();

                using (var file = new FileStream(path, FileMode.OpenOrCreate, FileAccess.Write, FileShare.Read))
                using (var writer = new BinaryWriter(file))
                {
                    file.SetLength(offset);
                    file.Position = offset;
                    writer.Write((int)data.Length);
                    writer.Write(data.GetBuffer(), 0, (int)data.Length);
                    writer.Write(0x4D504A32);
                    writer.Flush();
                    file.Flush(true);
                    offset = file.Position;
                }
            }
            pending.Clear();
            return true;
        }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
    }

    private void Read()
    {
        try
        {
            using (var file = File.OpenRead(path))
            using (var reader = new BinaryReader(file))
            {
                while (file.Length - file.Position >= 8)
                {
                    int length = reader.ReadInt32();
                    if (length < 29 || length > 1024 * 1024 || file.Length - file.Position < length + 4)
                        break;
                    byte[] bytes = reader.ReadBytes(length);
                    if (reader.ReadInt32() != 0x4D504A32)
                        break;
                    using (var block = new BinaryReader(new MemoryStream(bytes)))
                    {
                        var next = (TomatoMood)block.ReadByte();
                        DateTime at = new DateTime(block.ReadInt64(), DateTimeKind.Utc);
                        long left = block.ReadInt64();
                        long id = block.ReadInt64();
                        int count = block.ReadInt32();
                        if (!Enum.IsDefined(typeof(TomatoMood), next) || at.Year < 2000 || at.Year > 9998 ||
                            left < 0 || left > TimeSpan.FromMinutes(99).Ticks || id < 0 ||
                            count < 0 || count > 20000 || length != 29 + count * Entry.Size)
                            break;
                        var entries = new List<Entry>(count);
                        for (int i = 0; i < count; i++)
                            entries.Add(Entry.Read(block));
                        foreach (var entry in entries)
                            Add(entry, false);
                        mood = next;
                        anchor = at;
                        remaining = TimeSpan.FromTicks(left);
                        session = id;
                        if (id < (1L << 60))
                            lastTimerSession = Math.Max(lastTimerSession, id);
                    }
                    offset = file.Position;
                }
            }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        catch (ArgumentException) { }
        catch (InvalidDataException) { }
    }

    internal static void Verify()
    {
        var dir = Path.Combine(Path.GetTempPath(), "mp-activity-" + Guid.NewGuid().ToString("N"));
        var path = Path.Combine(dir, "activity.bin");
        var legacyPath = Path.Combine(dir, "session.bin");
        var breakPath = Path.Combine(dir, "interruption.bin");
        var utc = new DateTime(2026, 12, 12, 23, 58, 0, DateTimeKind.Utc);
        var zero = TimeSpan.Zero;
        var minute = TimeSpan.FromMinutes(1);
        try
        {
            VerifyInterruptedFocus(breakPath, utc.Date.AddHours(9));
            var oldClock = new Countdown(1);
            var legacy = new SessionJournal(legacyPath, TimeZoneInfo.Utc);
            legacy.Restore(oldClock, zero, utc.AddMinutes(-5));
            oldClock.Toggle(zero);
            legacy.Checkpoint(oldClock, zero, utc.AddMinutes(-5));
            oldClock.Advance(minute);
            legacy.Checkpoint(oldClock, minute, utc.AddMinutes(-4));
            oldClock.Reset();
            legacy.Checkpoint(oldClock, minute, utc.AddMinutes(-4));

            var clock = new Countdown(5);
            var log = new ActivityJournal(path, TimeZoneInfo.Utc);
            log.Restore(clock, zero, utc);
            if (!log.SetGoal(utc.Date, 480))
                Environment.Exit(40);
            clock.Toggle(zero);
            log.Checkpoint(clock, zero, utc);
            clock.Toggle(minute);
            log.Checkpoint(clock, minute, utc.AddMinutes(1));
            clock.Toggle(TimeSpan.FromMinutes(3));
            log.Checkpoint(clock, TimeSpan.FromMinutes(3), utc.AddMinutes(3));
            clock.Advance(TimeSpan.FromMinutes(7));
            log.Checkpoint(clock, TimeSpan.FromMinutes(7), utc.AddMinutes(7));
            clock.StartBreak(5, TimeSpan.FromMinutes(7));
            log.Checkpoint(clock, TimeSpan.FromMinutes(7), utc.AddMinutes(7));
            clock.EndBreak();
            log.Checkpoint(clock, TimeSpan.FromMinutes(9), utc.AddMinutes(9));

            var yesterday = log.GetDay(utc, TimeSpan.FromMinutes(9), true);
            var tomorrow = utc.AddDays(1);
            var today = log.GetDay(tomorrow, TimeSpan.FromMinutes(9), true);
            if (yesterday.FocusTicks != minute.Ticks * 2 || yesterday.FocusCount != 1 ||
                today.FocusTicks != minute.Ticks * 4 || today.FocusCount != 1 ||
                today.RestTicks != minute.Ticks * 2 || today.RestCount != 1 ||
                today.Entries.Find(item => item.Kind == 2 && item.Value == 2).Session == 0)
                Environment.Exit(41);
            if (!log.SetGoal(tomorrow.Date, 360) || log.Goal(utc.Date) != 480 ||
                log.Goal(tomorrow.Date) != 360 || log.Goal(tomorrow.AddYears(1)) != 360)
                Environment.Exit(42);

            using (var tail = new BinaryWriter(new FileStream(path, FileMode.Append)))
                tail.Write(100);
            log = new ActivityJournal(path, TimeZoneInfo.Utc);
            clock = new Countdown(5);
            log.Restore(clock, zero, utc.AddMinutes(10));
            today = log.GetDay(tomorrow, zero, true);
            if (today.FocusCount != 1 || today.RestTicks != minute.Ticks * 2 ||
                log.Goal(utc) != 480 || log.Goal(tomorrow) != 360 ||
                clock.Mood != TomatoMood.RestDone)
                Environment.Exit(43);

            clock.Reset();
            clock.Toggle(zero);
            log.Checkpoint(clock, zero, utc.AddMinutes(10));
            log = new ActivityJournal(path, TimeZoneInfo.Utc);
            clock = new Countdown(5);
            if (!log.Restore(clock, zero, utc.AddMinutes(16)) || clock.Mood != TomatoMood.Done ||
                log.GetDay(tomorrow, zero, false).FocusTicks != minute.Ticks * 9)
                Environment.Exit(44);
            var ranked = log.RankFocus(utc.Date, tomorrow.Date.AddDays(1), zero);
            if (ranked.Count != 2 || ranked[0].Ticks != minute.Ticks * 5 ||
                ranked[0].Start != utc || ranked[1].Ticks != minute.Ticks * 5)
                Environment.Exit(60);
            var clipped = log.RankFocus(tomorrow.Date, tomorrow.Date.AddDays(1), zero);
            if (clipped.Count != 2 || clipped[0].Ticks != minute.Ticks * 5 ||
                clipped[1].Ticks != minute.Ticks * 4)
                Environment.Exit(61);
            DateTime transition = tomorrow.Date.AddDays(1);
            if (log.Goal(tomorrow) != 360 || log.Goal(transition) != 360 || !log.ShouldAskForGoal(transition))
                Environment.Exit(53);
            log.SkipGoal(transition);
            if (log.ShouldAskForGoal(transition) || !log.ShouldAskForGoal(transition.AddDays(1)) ||
                log.Goal(transition) != 360 || log.Goal(utc.Date.AddDays(-1)) != GoalTimeInput.DefaultMinutes)
                Environment.Exit(54);
            if (log.SetGoal(transition, 1081) || !log.SetGoal(transition, 390) ||
                log.Goal(transition) != 390 || log.Goal(transition.AddDays(1)) != 390)
                Environment.Exit(55);
            log = new ActivityJournal(path, TimeZoneInfo.Utc);
            log.Restore(clock, zero, transition);
            if (log.Goal(transition) != 390 || log.Goal(transition.AddDays(1)) != 390 ||
                log.Goal(tomorrow) != 360 || log.Goal(utc) != 480 ||
                log.ShouldAskForGoal(transition))
                Environment.Exit(56);
            JournalWindow.VerifyGoalEditor(log);
            if (JournalWindow.PeriodStart(new DateTime(2026, 12, 13), 1).Day != 7 ||
                JournalWindow.Duration(TimeSpan.FromHours(19).Ticks) != "19:00" ||
                JournalWindow.Duration(TimeSpan.FromHours(2).Ticks) != "02:00" ||
                JournalWindow.Duration(TimeSpan.FromMinutes(25).Ticks) != "00:25" ||
                JournalWindow.Duration(TimeSpan.FromHours(751).Add(TimeSpan.FromMinutes(1)).Ticks) != "751:01")
                Environment.Exit(45);

            // Delete one date's portion of a session that crossed midnight.
            long id = log.GetDay(utc, zero, true).Entries.Find(entry => entry.Kind == 1).Session;
            if (!log.DeleteDayRow(tomorrow, 1, id) || log.DeleteDayRow(tomorrow, 1, id))
                Environment.Exit(85);
            log = new ActivityJournal(path, TimeZoneInfo.Utc);
            log.Restore(new Countdown(5), zero, transition);
            var afterDelete = log.GetDay(tomorrow, zero, true);
            if (log.GetDay(utc, zero, false).FocusTicks != minute.Ticks * 2 ||
                afterDelete.FocusTicks != minute.Ticks * 5 || afterDelete.FocusCount != 1 ||
                afterDelete.RestTicks != minute.Ticks * 2 || afterDelete.RestCount != 1)
                Environment.Exit(86);

            DateTime manualStart = DateTime.SpecifyKind(tomorrow.Date.AddHours(9), DateTimeKind.Utc);
            if (!log.SaveDaySession(tomorrow, 1, null, manualStart, TimeSpan.FromMinutes(25), transition))
                Environment.Exit(90);
            long manualId = log.lastManualSession;
            var corrected = TimeSpan.FromMinutes(45) + TimeSpan.FromSeconds(30);
            if (!log.SaveDaySession(tomorrow, 1, manualId, manualStart.AddHours(1), corrected, transition) ||
                log.SaveDaySession(tomorrow, 1, null, transition.AddMinutes(-1), minute + minute, transition) ||
                log.SaveDaySession(tomorrow, 1, null, transition.AddMinutes(-1), minute, transition.AddSeconds(-1)))
                Environment.Exit(91);

            log = new ActivityJournal(path, TimeZoneInfo.Utc);
            log.Restore(new Countdown(5), zero, transition);
            var edited = log.GetDay(tomorrow, zero, true);
            if (edited.FocusTicks != corrected.Ticks + 5 * minute.Ticks || edited.FocusCount != 2 ||
                edited.Entries.Find(item => item.Session == manualId).Start != manualStart.AddHours(1) ||
                log.RankDays(utc, transition, zero)[0].Ticks != edited.FocusTicks)
                Environment.Exit(92);

        }
        finally
        {
            foreach (var file in new[] { path, legacyPath, legacyPath + ".tmp", breakPath })
                if (File.Exists(file))
                    File.Delete(file);
            if (Directory.Exists(dir))
                Directory.Delete(dir);
        }
    }

    private static void VerifyInterruptedFocus(string path, DateTime start)
    {
        var zero = TimeSpan.Zero;
        var minute = TimeSpan.FromMinutes(1);
        var journal = new ActivityJournal(path, TimeZoneInfo.Utc);
        var clock = new Countdown(5);
        journal.Restore(clock, zero, start);
        clock.Toggle(zero);
        journal.Checkpoint(clock, zero, start);
        if (!clock.StartBreak(2, minute) || clock.InterruptedFocus != TimeSpan.FromMinutes(4))
            Environment.Exit(93);
        journal.Checkpoint(clock, minute, start + minute);
        var focusId = journal.GetDay(start, minute, true).Entries[0].Session;
        if (journal.CanDeleteDayRow(false, focusId))
            Environment.Exit(93);

        journal = new ActivityJournal(path, TimeZoneInfo.Utc);
        clock = new Countdown(30);
        if (journal.Restore(clock, zero, start.AddMinutes(2)) || clock.Mood != TomatoMood.Rest ||
            clock.Seconds(zero) != 60 || clock.InterruptedFocus != TimeSpan.FromMinutes(4))
            Environment.Exit(94);

        journal = new ActivityJournal(path, TimeZoneInfo.Utc);
        clock = new Countdown(30);
        if (!journal.Restore(clock, zero, start.AddMinutes(6)) || clock.Mood != TomatoMood.Paused ||
            clock.Seconds(zero) != 240)
            Environment.Exit(94);

        if (!clock.StartBreak(5, zero))
            Environment.Exit(95);
        journal.Checkpoint(clock, zero, start.AddMinutes(6));
        clock.EndBreak();
        clock.Toggle(minute);
        journal.Checkpoint(clock, minute, start.AddMinutes(7));
        if (clock.Mood != TomatoMood.Focus || clock.Seconds(minute) != 240 ||
            !clock.Advance(TimeSpan.FromMinutes(5)))
            Environment.Exit(95);
        journal.Checkpoint(clock, TimeSpan.FromMinutes(5), start.AddMinutes(11));

        journal = new ActivityJournal(path, TimeZoneInfo.Utc);
        journal.Restore(new Countdown(5), zero, start.AddMinutes(12));
        var day = journal.GetDay(start, zero, true);
        if (day.FocusTicks != TimeSpan.FromMinutes(5).Ticks || day.FocusCount != 1 ||
            day.RestTicks != TimeSpan.FromMinutes(3).Ticks || day.RestCount != 2 ||
            day.Entries.Exists(entry => entry.Kind == 1 && entry.Session != focusId) ||
            day.Entries.FindAll(entry => entry.Kind == 2 && entry.Value == 1).Count != 1 ||
            day.Entries.FindAll(entry => entry.Kind == 2 && entry.Value == 2).Count != 1)
            Environment.Exit(96);
    }

    internal struct Entry
    {
        internal const int Size = 37;
        internal byte Kind;
        internal DateTime Date, Start;
        internal long Ticks, Session;
        internal int Value;

        internal void Write(BinaryWriter writer)
        {
            writer.Write(Kind);
            writer.Write(Date.Ticks);
            writer.Write(Start.Ticks);
            writer.Write(Ticks);
            writer.Write(Session);
            writer.Write(Value);
        }

        internal static Entry Read(BinaryReader reader)
        {
            var entry = new Entry
            {
                Kind = reader.ReadByte(),
                Date = new DateTime(reader.ReadInt64()).Date,
                Start = new DateTime(reader.ReadInt64(), DateTimeKind.Utc),
                Ticks = reader.ReadInt64(), Session = reader.ReadInt64(), Value = reader.ReadInt32()
            };
            if (entry.Kind < 1 || entry.Kind > 6 || entry.Date.Year < 2000 || entry.Date.Year > 9998 ||
                entry.Ticks < 0 || entry.Ticks > TimeSpan.FromDays(2).Ticks || entry.Session < 0 ||
                entry.Value < 0 || entry.Value > 2880 || (entry.Kind == 4 && entry.Value > 1440))
                throw new InvalidDataException();

            return entry;
        }
    }

    internal sealed class DayActivity
    {
        internal long FocusTicks, RestTicks;
        internal int FocusCount, RestCount;
        internal readonly List<Entry> Entries = new List<Entry>();

        internal void RemoveRow(byte kind, long id)
        {
            Entries.RemoveAll(entry => entry.Kind == kind && entry.Session == id);
            FocusTicks = RestTicks = 0;
            FocusCount = RestCount = 0;
            foreach (var entry in Entries)
                Apply(entry, false);
        }

        internal void Apply(Entry entry, bool details)
        {
            if (entry.Kind == 1 || entry.Kind == 3)
            {
                FocusTicks += entry.Ticks;
                FocusCount += entry.Kind == 3 ? entry.Value : entry.Value == 1 ? 1 : 0;
            }
            else if (entry.Kind == 2)
            {
                RestTicks += entry.Ticks;
                if (entry.Value != 0)
                    RestCount++;
            }
            if (details)
                Entries.Add(entry);
        }
    }
}








