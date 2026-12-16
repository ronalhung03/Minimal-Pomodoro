using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

internal sealed class JournalWindow : Form
{
    private readonly StudioTheme theme = new StudioTheme();
    private readonly Font bodyType = new Font("Segoe UI", 11);
    private readonly Font chartType = new Font("Segoe UI", 10.5f);
    private readonly Font summaryType = new Font("Segoe UI Semibold", 14);
    private readonly ActivityJournal journal;
    private readonly Func<TimeSpan> elapsed;
    private readonly Button[] modes = new Button[4];
    private int viewMode;
    private readonly Label period = new Label();
    private readonly Label targetLabel = new Label { Text = Locale.T("Mục tiêu"), TextAlign = ContentAlignment.MiddleRight };
    private readonly MonthPicker month = new MonthPicker();
    private bool settingMonth;
    private readonly Label headline = new Label();
    private readonly Label secondary = new Label();
    private readonly Label headlineUnit = new Label();
    private readonly ListView dayEntries = new ListView();
    private readonly Panel dayTools = new Panel();
    private readonly ComboBox typeFilter = new ComboBox(), statusFilter = new ComboBox();
    private readonly StudioButton deleteRow = new StudioButton();
    private readonly StudioButton addSession = new StudioButton(), editSession = new StudioButton();
    private readonly List<DayRow> dayRows = new List<DayRow>();
    private int durationSort;
    private readonly ImageList dayRowHeight = new ImageList();
    private readonly Font tableStrong = new Font("Segoe UI Semibold", 11);
    private readonly ListView monthEntries = new ListView();
    private ListView entries;
    private readonly ReportStamp[] reports = new ReportStamp[4];
    private int presentedView = -1;
    private Size presentedSize;
    private BatteryChart.Day[] weekCells;
    private Totals weekTotals, monthTotals;
    private readonly BatteryChart dayChart, weekChart;
    private BatteryChart chart;
    private readonly WeeklyRankChart ranking;
    private readonly MonthHeatmap heatmap;
    private readonly YearActivityChart yearChart;
    private readonly Button goal;
    private readonly GoalTimeInput goalMinutes = new GoalTimeInput();
    private readonly Button forward;
    private readonly TomatoSprite mascot = new TomatoSprite();
    private readonly Color paper, ink, muted, surface;
    private readonly System.Windows.Forms.Timer refresh = new System.Windows.Forms.Timer { Interval = 15000 };
    private DateTime selected;
    private DateTime? monthSelection;
    private DateTime celebratedDate;

    internal JournalWindow(ActivityJournal journal, Func<TimeSpan> elapsed)
    {
        this.journal = journal;
        this.elapsed = elapsed;
        paper = theme.Background;
        surface = theme.Surface;
        ink = theme.Ink;
        muted = theme.Muted;

        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(544, 472);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        Text = Locale.T("Nhật ký · ") + Program.AppName;
        BackColor = paper;
        ForeColor = ink;
        Font = bodyType;
        KeyPreview = true;
        DoubleBuffered = true;

        string[] labels = { Locale.T("Ngày"), Locale.T("Tuần"), Locale.T("Tháng"), Locale.T("Năm") };
        for (int i = 0; i < labels.Length; i++)
        {
            int choice = i;
            modes[i] = AddButton(labels[i], 18 + i * 57, 15, 53, 27,
                delegate { ChangeMode(choice); });
        }
        PaintModeButtons();
        AddButton("‹", 443, 15, 37, 27, delegate { MovePeriod(-1); }).AccessibleName = Locale.T("Kỳ trước");
        forward = AddButton("›", 488, 15, 37, 27, delegate { MovePeriod(1); });
        forward.AccessibleName = Locale.T("Kỳ sau");
        SetLabel(period, 18, 51, 193, 24, muted);
        month.SetBounds(18, 48, 112, 26);
        month.AccessibleName = Locale.T("Chọn tháng và năm");
        month.ValueChanged += delegate
        {
            if (!settingMonth && viewMode == 2)
            {
                selected = new DateTime(month.Value.Year, month.Value.Month, 1);
                RefreshView();
            }
        };
        Controls.Add(month);
        SetLabel(targetLabel, 225, 48, 90, 26, ink);
        goalMinutes.SetBounds(322, 46, 146, 30);
        goalMinutes.Confirmed += delegate { SaveGoal(); };
        goalMinutes.Edited += delegate
        {
            if (goal != null)
                goal.Text = Locale.T("Lưu");
        };
        Controls.Add(goalMinutes);
        goal = AddButton(Locale.T("Lưu"), 476, 46, 52, 30, SaveGoal);
        goal.BackColor = StudioTheme.Primary;
        goal.ForeColor = StudioTheme.PrimaryText;
        goal.AccessibleName = Locale.T("Lưu mục tiêu từ hôm nay");
        SetLabel(headline, 18, 80, 508, 32, ink);
        headline.Font = summaryType;
        headline.TextAlign = ContentAlignment.MiddleLeft;
        SetLabel(secondary, 18, 115, 508, 39, muted);
        SetLabel(headlineUnit, 0, 0, 0, 0, muted);
        headlineUnit.Font = chartType;
        headlineUnit.TextAlign = ContentAlignment.MiddleLeft;

        dayChart = new BatteryChart(ink, surface);
        dayChart.SetBounds(18, 159, 428, 68);
        weekChart = new BatteryChart(ink, surface);
        weekChart.SetBounds(18, 145, 508, 113);
        weekChart.DaySelected += ShowDate;
        chart = dayChart;
        ranking = new WeeklyRankChart(ink, surface);
        ranking.SetBounds(18, 287, 508, 154);
        Controls.Add(ranking);
        heatmap = new MonthHeatmap(ink);
        heatmap.SetBounds(224, 85, 302, 110);
        heatmap.DaySelected += delegate(DateTime date) { SelectDateRow(date, true); };
        Controls.Add(heatmap);
        yearChart = new YearActivityChart(ink, muted, surface);
        yearChart.SetBounds(18, 85, 508, 359);
        yearChart.MonthSelected += delegate(DateTime date)
        {
            selected = date;
            ChangeMode(2);
        };
        Controls.Add(yearChart);
        dayChart.Font = weekChart.Font = ranking.Font = heatmap.Font = yearChart.Font = chartType;
        dayChart.BackColor = weekChart.BackColor = theme.Card;
        ranking.BackColor = theme.Card;
        yearChart.BackColor = theme.Card;
        Controls.Add(dayChart);
        Controls.Add(weekChart);
        mascot.SetBounds(456, 160, 69, 56);
        Controls.Add(mascot);
        mascot.BringToFront();

        ConfigureList(dayEntries, Locale.T("Lượt trong ngày"), DurationHeader, Locale.T("Trạng thái"));
        dayRowHeight.ImageSize = new Size(1, 28);
        dayEntries.SmallImageList = dayRowHeight;
        dayEntries.OwnerDraw = true;
        dayEntries.DrawColumnHeader += DrawDayHeader;
        dayEntries.DrawSubItem += DrawDayCell;
        ConfigureDayTools();
        ConfigureList(monthEntries, Locale.T("Ngày"), Locale.T("Tập trung"), Locale.T("Nghỉ"));
        monthEntries.SmallImageList = dayRowHeight;
        monthEntries.OwnerDraw = true;
        monthEntries.DrawColumnHeader += DrawMonthHeader;
        monthEntries.DrawSubItem += DrawMonthCell;
        entries = dayEntries;
        monthEntries.SelectedIndexChanged += delegate
        {
            if (viewMode == 2 && monthEntries.SelectedItems.Count > 0)
            {
                monthSelection = (DateTime)monthEntries.SelectedItems[0].Tag;
                heatmap.SelectedDate = monthSelection;
            }
        };
        monthEntries.ItemActivate += delegate
        {
            if (monthEntries.SelectedItems.Count != 0 && monthEntries.SelectedItems[0].Tag is DateTime)
                ShowDate((DateTime)monthEntries.SelectedItems[0].Tag);
        };
        refresh.Tick += delegate { RefreshView(); };
        VisibleChanged += delegate { refresh.Enabled = Visible; };
        FormClosing += delegate(object sender, FormClosingEventArgs e)
        {
            if (e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Hide();
            }
        };
        KeyDown += delegate(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape)
                Hide();
        };
    }

    private void ConfigureList(ListView list, string first, string second, string third)
    {
        list.SetBounds(18, 290, 508, 156);
        list.View = View.Details;
        list.FullRowSelect = true;
        list.MultiSelect = false;
        list.HideSelection = false;
        list.BackColor = theme.Card;
        list.ForeColor = ink;
        list.BorderStyle = BorderStyle.None;
        list.Columns.Add(first, 168);
        list.Columns.Add(second, 137);
        list.Columns.Add(third, 160);
        list.Visible = false;
        Controls.Add(list);
    }

    private void ConfigureDayTools()
    {
        dayTools.BackColor = theme.Card;
        dayTools.Visible = false;
        Controls.Add(dayTools);
        ConfigureFilter(typeFilter, "Lọc loại", Locale.T("Mọi loại"), Locale.T("Tập trung"), Locale.T("Nghỉ"));
        ConfigureFilter(statusFilter, "Lọc trạng thái", Locale.T("Mọi trạng thái"),
            DailyStatusText(DailyStatus.Complete), DailyStatusText(DailyStatus.EndedEarly),
            DailyStatusText(DailyStatus.Logged), DailyStatusText(DailyStatus.Imported));

        addSession.Text = Locale.T("Thêm phiên");
        addSession.BackColor = StudioTheme.Primary;
        addSession.ForeColor = StudioTheme.PrimaryText;
        addSession.Click += delegate { OpenSessionEditor(null); };
        editSession.Text = Locale.T("Sửa");
        editSession.AccessibleName = Locale.T("Sửa phiên đã chọn");
        editSession.BackColor = surface;
        editSession.ForeColor = ink;
        editSession.Enabled = false;
        editSession.Click += delegate
        {
            DayRow row = SelectedDayRow();
            if (CanEditSession(row))
                OpenSessionEditor(row);
        };
        dayTools.Controls.AddRange(new Control[] { addSession, editSession });
        deleteRow.Text = Locale.T("Xóa");
        deleteRow.AccessibleName = Locale.T("Xóa dòng đã chọn");
        deleteRow.BackColor = theme.FocusWash;
        deleteRow.ForeColor = ink;
        deleteRow.Enabled = false;
        deleteRow.Click += delegate { ConfirmDeleteDayRow(); };
        dayTools.Controls.Add(deleteRow);
        dayEntries.SelectedIndexChanged += delegate { UpdateDayActions(); };
        dayEntries.ColumnClick += delegate(object sender, ColumnClickEventArgs e)
        {
            if (e.Column != 1)
                return;
            durationSort = durationSort == 0 ? -1 : durationSort == -1 ? 1 : 0;
            dayEntries.Columns[1].Text = DurationHeader;
            RenderDayRows();
        };
    }

    private string DurationHeader
    {
        get
        {
            return Locale.T("Thời lượng (phút:giây)") +
                (durationSort < 0 ? " ↓" : durationSort > 0 ? " ↑" : " ↕");
        }
    }

    private void ConfigureFilter(ComboBox filter, string accessibleName, params string[] options)
    {
        filter.DropDownStyle = ComboBoxStyle.DropDownList;
        filter.BackColor = theme.Card;
        filter.ForeColor = ink;
        filter.Items.AddRange(options);
        filter.SelectedIndex = 0;
        filter.AccessibleName = Locale.T(accessibleName);
        filter.SelectedIndexChanged += delegate { RenderDayRows(); };
        dayTools.Controls.Add(filter);
    }

    private DateTime Today { get { return journal.Local(DateTime.UtcNow).Date; } }

    internal int ViewIndex { get { return viewMode; } }
    internal DateTime SelectedPeriod { get { return selected; } }

    internal void Open()
    {
        OpenAt(0, Today);
    }

    internal void OpenAt(int mode, DateTime date)
    {
        selected = date;
        int saved = journal.Goal(Today);
        goalMinutes.SetMinutes(Math.Min(saved, GoalTimeInput.MaxMinutes));
        goal.Text = Locale.T("Lưu");
        ChangeMode(mode);
        Show();
        RefreshView();
        Activate();
    }


    internal void UpdateIfOpen()
    {
        if (Visible)
            RefreshView();
    }

    private void ChangeMode(int next)
    {
        viewMode = next;
        PaintModeButtons();
        RefreshView();
    }

    private void PaintModeButtons()
    {
        for (int i = 0; i < modes.Length; i++)
        {
            modes[i].BackColor = i == viewMode ? StudioTheme.Primary : surface;
            modes[i].ForeColor = i == viewMode ? StudioTheme.PrimaryText : ink;
            modes[i].AccessibleDescription = i == viewMode ? Locale.T("Đang chọn") : "";
        }
    }

    private void ShowDate(DateTime date)
    {
        if (date > Today)
            return;
        selected = date;
        ChangeMode(0);
    }

    private void MovePeriod(int direction)
    {
        switch (viewMode)
        {
            case 1: selected = selected.AddDays(7 * direction); break;
            case 2: selected = selected.AddMonths(direction); break;
            case 3: selected = selected.AddYears(direction); break;
            default: selected = selected.AddDays(direction); break;
        }
        if (selected > Today)
            selected = Today;
        RefreshView();
    }

    private void RefreshView()
    {
        int view = viewMode;
        DateTime current = Today;
        TimeSpan now = elapsed();
        DateTime from = PeriodStart(selected, view);
        DateTime to = PeriodEnd(from, view);
        var stamp = new ReportStamp
        {
            Start = from, Today = current, Revision = journal.Revision,
            Live = from <= current && current < to ? journal.LiveSlice(now) : 0
        };
        bool refreshData = !reports[view].Matches(stamp);
        bool layoutChanged = presentedView != view || presentedSize != ClientSize;
        if (!refreshData && !layoutChanged)
            return;

        if (layoutChanged)
            LayoutReport(view);

        forward.Enabled = to <= current;
        period.Text = view == 0 ? selected.ToString("dd/MM/yyyy") :
            view == 1 ? from.ToString("dd/MM") + " – " + to.AddDays(-1).ToString("dd/MM/yyyy") :
            from.ToString("yyyy");

        switch (view)
        {
            case 0:
                ShowDay(now, refreshData);
                break;
            case 1:
                ShowWeek(from, to, current, now, refreshData);
                break;
            case 2:
                ShowMonth(from, to, current, now, refreshData);
                break;
            default:
                if (refreshData)
                    ShowYear(from, current, now);
                break;
        }

        reports[view] = stamp;
    }

    private void LayoutReport(int view)
    {
        SuspendLayout();
        try
        {
            entries = view == 2 ? monthEntries : dayEntries;
            chart = view == 1 ? weekChart : dayChart;
            if (presentedSize != ClientSize)
                LayoutCharts();

            period.Visible = view != 2;
            month.Visible = heatmap.Visible = view == 2;
            dayChart.Visible = view == 0;
            weekChart.Visible = ranking.Visible = view == 1;
            secondary.Height = (view == 1 ? 24 : 39) * ClientSize.Height / 472;
            mascot.Visible = view == 0;
            dayEntries.Visible = view == 0;
            dayTools.Visible = view == 0;
            monthEntries.Visible = view == 2;
            headline.Visible = secondary.Visible = view != 3;
            headlineUnit.Hide();
            secondary.Top = (view == 2 ? 128 : 115) * ClientSize.Height / 472;
            yearChart.Visible = view == 3;
            headline.Width = secondary.Width = view == 2 ? heatmap.Left - headline.Left - 12 : entries.Width;
            presentedView = view;
            presentedSize = ClientSize;
        }
        finally { ResumeLayout(false); }
        Invalidate();
    }

    private void LayoutCharts()
    {
        int height = ClientSize.Height;
        dayChart.Width = mascot.Left - dayChart.Left - 10;
        dayChart.Top = 159 * height / 472;
        dayChart.Height = 68 * height / 472;
        weekChart.Top = 145 * height / 472;
        weekChart.Height = 113 * height / 472;
        ranking.Top = weekChart.Bottom + 20 * height / 472;
        ranking.Height = 163 * height / 472;

        int rowHeight = Math.Max(bodyType.Height + 8, height * 28 / 472);
        if (dayRowHeight.ImageSize.Height != rowHeight)
            dayRowHeight.ImageSize = new Size(1, rowHeight);
        int gap = Math.Max(6, height * 8 / 472);
        int toolHeight = Math.Max(typeFilter.PreferredHeight, statusFilter.PreferredHeight);
        dayTools.SetBounds(dayEntries.Left, dayChart.Bottom + 16, dayEntries.Width, toolHeight);
        int filterWidth = dayTools.Width * 23 / 100;
        typeFilter.SetBounds(gap, 0, filterWidth, toolHeight);
        statusFilter.SetBounds(gap * 2 + filterWidth, 0, filterWidth, toolHeight);
        int deleteWidth = dayTools.Width * 12 / 100;
        deleteRow.SetBounds(dayTools.Width - gap - deleteWidth, 0, deleteWidth, toolHeight);
        editSession.SetBounds(deleteRow.Left - gap - deleteWidth, 0, deleteWidth, toolHeight);
        int addWidth = dayTools.Width * 20 / 100;
        addSession.SetBounds(editSession.Left - gap - addWidth, 0, addWidth, toolHeight);
        dayEntries.Top = dayTools.Bottom + gap / 2;
        dayEntries.Height = height - dayEntries.Top - 20;
        int contentWidth = Math.Max(1, dayEntries.ClientSize.Width - SystemInformation.VerticalScrollBarWidth - 2);
        dayEntries.Columns[0].Width = contentWidth * 33 / 100;
        dayEntries.Columns[1].Width = contentWidth * 34 / 100;
        dayEntries.Columns[2].Width = contentWidth - dayEntries.Columns[0].Width - dayEntries.Columns[1].Width;
        monthEntries.Top = heatmap.Bottom + 10;
        monthEntries.Height = height - monthEntries.Top - 20;
        int monthWidth = Math.Max(1, monthEntries.ClientSize.Width - SystemInformation.VerticalScrollBarWidth - 2);
        monthEntries.Columns[0].Width = monthWidth * 43 / 100;
        monthEntries.Columns[1].Width = monthWidth * 28 / 100;
        monthEntries.Columns[2].Width = monthWidth - monthEntries.Columns[0].Width - monthEntries.Columns[1].Width;
    }


    private void ShowWeek(DateTime from, DateTime to, DateTime current, TimeSpan now, bool refreshData)
    {
        if (refreshData)
        {
            weekTotals = Sum(from, to, current, now, true);
            weekCells = new BatteryChart.Day[7];
            for (int i = 0; i < weekCells.Length; i++)
            {
                DateTime date = from.AddDays(i);
                var day = journal.GetDay(date, now, false);
                weekCells[i] = new BatteryChart.Day { Date = date, Focus = day.FocusTicks, Rest = day.RestTicks,
                    Goal = journal.Goal(date), Future = date > current };
            }
            weekChart.ShowWeek(weekCells);
            ranking.ShowRanking(journal.RankDays(from, to, now));
        }

        headline.Text = Locale.T("Tập trung ") + Duration(weekTotals.Focus);
        ShowFocusUnit(weekTotals.Focus);
        secondary.Text = Locale.Sessions(weekTotals.FocusCount) + " · " +
            weekTotals.Reached + "/" + weekTotals.TargetDays + Locale.T(" ngày đạt · ") +
            weekTotals.Exceeded + Locale.T(" ngày vượt");
    }

    private void ShowMonth(DateTime from, DateTime to, DateTime current, TimeSpan now, bool refreshData)
    {
        if (refreshData)
        {
            settingMonth = true;
            try
            {
                if (month.MaxDate != current)
                    month.MaxDate = current;
                month.Value = from < month.MinDate ? month.MinDate : from;
            }
            finally { settingMonth = false; }

            var cells = new List<MonthHeatmap.Day>(DateTime.DaysInMonth(from.Year, from.Month));
            monthTotals = new Totals();
            for (DateTime date = from; date < to; date = date.AddDays(1))
            {
                var day = journal.GetDay(date, now, false);
                bool future = date > current;
                if (!future)
                {
                    monthTotals.Focus += day.FocusTicks;
                    monthTotals.Rest += day.RestTicks;
                }
                cells.Add(new MonthHeatmap.Day
                {
                    Date = date, Focus = day.FocusTicks, Rest = day.RestTicks,
                    Target = journal.Goal(date), Future = future, Today = date == current
                });
            }

            if (monthSelection.HasValue && (monthSelection.Value < from || monthSelection.Value >= to))
                monthSelection = null;
            heatmap.ShowMonth(cells);
            heatmap.SelectedDate = monthSelection;
            ShowMonthRows(cells);
        }

        headline.Text = Locale.T("Tập trung ") + Duration(monthTotals.Focus);
        secondary.Text = Locale.T("Nghỉ ") + Duration(monthTotals.Rest);
        ShowFocusUnit(monthTotals.Focus);
    }

    private struct ReportStamp
    {
        internal DateTime Start, Today;
        internal long Revision, Live;

        internal bool Matches(ReportStamp other)
        {
            return Start == other.Start && Today == other.Today && Revision == other.Revision && Live == other.Live;
        }
    }


    private void ShowDay(TimeSpan now, bool refreshRows)
    {
        var day = journal.GetDay(selected, now, refreshRows);
        int target = journal.Goal(selected);
        headline.Text = Locale.T("Tập trung ") + Duration(day.FocusTicks) + (target > 0 ?
            " / " + Duration((long)target * TimeSpan.TicksPerMinute) : "");
        ShowFocusUnit(day.FocusTicks);
        secondary.Text = Locale.Sessions(day.FocusCount) + Locale.T(" hoàn tất · Nghỉ ") + Duration(day.RestTicks) +
            " · " + Locale.Breaks(day.RestCount);
        mascot.Mood = target > 0 && day.FocusTicks >= target * TimeSpan.TicksPerMinute ?
            TomatoMood.Done : day.FocusTicks > 0 ? TomatoMood.Focus : TomatoMood.Ready;
        if (refreshRows)
            dayChart.ShowDay(day.FocusTicks, target);
        if (Visible && selected == Today && celebratedDate != selected && target > 0 &&
            day.FocusTicks >= target * TimeSpan.TicksPerMinute)
        {
            celebratedDate = selected;
            chart.Celebrate();
        }
        if (!refreshRows)
            return;

        dayRows.Clear();
        DateTime date = selected.Date;
        var focusRows = new Dictionary<long, DayRow>();
        var breakRows = new Dictionary<long, DayRow>();
        foreach (var entry in day.Entries)
        {
            if (entry.Kind == 3)
            {
                dayRows.Add(new DayRow { Date = date, Start = "", Kind = 3, Ticks = entry.Ticks,
                    Session = entry.Session, Status = DailyStatus.Imported });
                continue;
            }

            var grouped = entry.Kind == 2 ? breakRows : focusRows;
            DayRow row;
            if (!grouped.TryGetValue(entry.Session, out row))
            {
                row = new DayRow { Date = date, Start = journal.Local(entry.Start).ToString("HH:mm"),
                    Kind = entry.Kind, Session = entry.Session, Status = DailyStatus.Logged };
                grouped.Add(entry.Session, row);
                dayRows.Add(row);
            }
            row.Ticks += entry.Ticks;
            if (entry.Value > 0)
                row.Status = entry.Value == 1 ? DailyStatus.Complete : DailyStatus.EndedEarly;
        }
        dayRows.Sort((left, right) =>
        {
            int order = String.CompareOrdinal(left.Start, right.Start);
            return order != 0 ? order : left.Session.CompareTo(right.Session);
        });
        RenderDayRows();
    }

    private DayRow SelectedDayRow()
    {
        return dayEntries.SelectedItems.Count == 0 ? null : dayEntries.SelectedItems[0].Tag as DayRow;
    }

    private void RenderDayRows()
    {
        if (viewMode != 0 || presentedView != 0)
            return;

        DayRow previous = SelectedDayRow();
        int top = dayEntries.Items.Count == 0 || dayEntries.TopItem == null ? 0 : dayEntries.TopItem.Index;
        var visible = new List<int>();
        for (int i = 0; i < dayRows.Count; i++)
        {
            var row = dayRows[i];
            if (typeFilter.SelectedIndex == 1 && row.Rest || typeFilter.SelectedIndex == 2 && !row.Rest)
                continue;
            if (statusFilter.SelectedIndex > 0 && statusFilter.SelectedIndex != (int)row.Status + 1)
                continue;
            visible.Add(i);
        }
        if (durationSort != 0)
            visible.Sort(delegate(int left, int right)
            {
                int order = dayRows[left].Ticks.CompareTo(dayRows[right].Ticks);
                return order == 0 ? left.CompareTo(right) : order * durationSort;
            });

        dayEntries.BeginUpdate();
        try
        {
            dayEntries.Items.Clear();
            foreach (int index in visible)
            {
                DayRow row = dayRows[index];
                string type = row.Rest ? Locale.T("Nghỉ") : Locale.T("Tập trung");
                string label = row.Start.Length > 0 ? row.Start + " · " + type : type;
                AddRow(label, SessionDuration(row.Ticks), DailyStatusText(row.Status), row);
                if (previous != null && previous.Date == row.Date && previous.Kind == row.Kind &&
                    previous.Session == row.Session)
                {
                    var item = dayEntries.Items[dayEntries.Items.Count - 1];
                    item.Selected = true;
                    item.Focused = true;
                }
            }
            if (visible.Count == 0)
                AddRow(Locale.T(dayRows.Count == 0 ? "Chưa có lượt nào" : "Không có dòng khớp bộ lọc"), "", "", null);
            if (top > 0 && top < dayEntries.Items.Count)
                dayEntries.TopItem = dayEntries.Items[top];
        }
        finally { dayEntries.EndUpdate(); }
        UpdateDayActions();
    }

    private void UpdateDayActions()
    {
        DayRow row = SelectedDayRow();
        deleteRow.Enabled = row != null && journal.CanDeleteDayRow(row.Kind == 3, row.Session);
        editSession.Enabled = CanEditSession(row);
        addSession.Enabled = selected.Date <= Today;
    }

    private bool CanEditSession(DayRow row)
    {
        return row != null && row.Kind != 3 && journal.CanDeleteDayRow(false, row.Session);
    }

    private void OpenSessionEditor(DayRow row)
    {
        DateTime date = row == null ? selected.Date : row.Date;
        DateTime localNow = journal.Local(DateTime.UtcNow);
        DateTime suggested = date == localNow.Date
            ? (localNow.AddMinutes(-25) < date ? date : localNow.AddMinutes(-25))
            : date.AddHours(9);
        using (var dialog = new Form
        {
            Text = Locale.T(row == null ? "Thêm phiên" : "Sửa phiên"),
            StartPosition = FormStartPosition.CenterParent, FormBorderStyle = FormBorderStyle.FixedDialog,
            ClientSize = new Size(352, 224), AutoScaleMode = AutoScaleMode.Dpi,
            AutoScaleDimensions = new SizeF(96, 96), BackColor = theme.Card, ForeColor = ink,
            Font = chartType, MinimizeBox = false, MaximizeBox = false, ShowInTaskbar = false
        })
        {
            var type = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Enabled = row == null };
            type.Items.AddRange(new[] { Locale.T("Tập trung"), Locale.T("Nghỉ") });
            type.SelectedIndex = row != null && row.Rest ? 1 : 0;
            type.SetBounds(190, 42, 142, 28);
            var start = new TextBox { Text = row == null ? suggested.ToString("HH:mm") : row.Start,
                MaxLength = 5, AccessibleName = Locale.T("Bắt đầu (HH:mm)") };
            var length = new TextBox { Text = row == null ? "25:00" : SessionDuration(row.Ticks),
                MaxLength = 7, AccessibleName = Locale.T("Thời lượng (phút:giây)") };
            start.SetBounds(190, 76, 142, 28);
            length.SetBounds(190, 110, 142, 28);
            var error = EditorLabel("", 18, 147, 314, 32);
            error.ForeColor = muted;
            var cancel = new StudioButton { Text = Locale.T("Hủy"), DialogResult = DialogResult.Cancel,
                BackColor = surface, ForeColor = ink };
            var save = new StudioButton { Text = Locale.T("Lưu"),
                BackColor = StudioTheme.Primary, ForeColor = StudioTheme.PrimaryText };
            cancel.SetBounds(144, 183, 88, 30);
            save.SetBounds(242, 183, 90, 30);
            dialog.Controls.AddRange(new Control[]
            {
                EditorLabel(date.ToString("dd/MM/yyyy"), 18, 10, 314, 26),
                EditorLabel(Locale.T("Loại phiên"), 18, 42, 160, 28), type,
                EditorLabel(start.AccessibleName, 18, 76, 160, 28), start,
                EditorLabel(length.AccessibleName, 18, 110, 166, 28), length,
                error, cancel, save
            });
            dialog.AcceptButton = save;
            dialog.CancelButton = cancel;
            dialog.ActiveControl = start;
            save.Click += delegate
            {
                DateTime time, utcStart;
                TimeSpan duration;
                DateTime now = DateTime.UtcNow;
                if (!DateTime.TryParseExact(start.Text.Trim(), "HH:mm",
                    System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out time))
                {
                    error.Text = Locale.T("Nhập giờ bắt đầu dạng HH:mm.");
                    start.Focus();
                    return;
                }
                if (!TryParseSessionDuration(length.Text.Trim(), out duration))
                {
                    error.Text = Locale.T("Nhập thời lượng dạng phút:giây, ví dụ 45:30.");
                    length.Focus();
                    return;
                }
                if (!journal.TryGetSessionStart(date, time.TimeOfDay, duration, now, out utcStart))
                {
                    error.Text = Locale.T("Phiên phải nằm trong ngày này và đã kết thúc.");
                    return;
                }
                if (!journal.SaveDaySession(date, (byte)(type.SelectedIndex + 1), row == null ? (long?)null : row.Session,
                    utcStart, duration, now))
                {
                    error.Text = Locale.T("Không lưu được phiên. Thử lại nhé.");
                    return;
                }
                dialog.DialogResult = DialogResult.OK;
            };
            if (dialog.ShowDialog(this) == DialogResult.OK)
                RefreshView();
        }
    }

    private static Label EditorLabel(string text, int x, int y, int width, int height)
    {
        var label = new Label { Text = text, TextAlign = ContentAlignment.MiddleLeft };
        label.SetBounds(x, y, width, height);
        return label;
    }

    private static bool TryParseSessionDuration(string text, out TimeSpan duration)
    {
        duration = TimeSpan.Zero;
        var parts = text.Split(':');
        int minutes, seconds;
        var culture = System.Globalization.CultureInfo.InvariantCulture;
        const System.Globalization.NumberStyles digits = System.Globalization.NumberStyles.None;
        if (parts.Length != 2 || parts[1].Length != 2 ||
            !int.TryParse(parts[0], digits, culture, out minutes) || minutes > 1440 ||
            !int.TryParse(parts[1], digits, culture, out seconds) || seconds > 59)
            return false;
        duration = TimeSpan.FromSeconds(minutes * 60 + seconds);
        return duration > TimeSpan.Zero && duration <= TimeSpan.FromDays(1);
    }

    private void ConfirmDeleteDayRow()
    {
        DayRow row = SelectedDayRow();
        if (row == null || !journal.CanDeleteDayRow(row.Kind == 3, row.Session))
            return;

        string type = Locale.T(row.Kind == 3 ? "Tổng từ bản trước" : row.Rest ? "Nghỉ" : "Tập trung");
        using (var dialog = new Form
        {
            Text = Locale.T("Xóa dòng này?"), StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog, ClientSize = new Size(318, 166),
            AutoScaleMode = AutoScaleMode.Dpi, AutoScaleDimensions = new SizeF(96, 96),
            BackColor = theme.Card, ForeColor = ink, Font = chartType,
            MinimizeBox = false, MaximizeBox = false, ShowInTaskbar = false
        })
        {
            var tomato = new TomatoSprite { Mood = TomatoMood.Ready };
            tomato.SetBounds(14, 12, 50, 50);
            var title = new Label { Text = Locale.T("Xóa dòng này?"), Font = tableStrong };
            title.SetBounds(74, 14, 230, 26);
            string date = row.Date.ToString("dd/MM/yyyy");
            var details = new Label { Text = type + " · " + SessionDuration(row.Ticks) + Environment.NewLine +
                date + (row.Start.Length == 0 ? "" : " · " + row.Start), ForeColor = muted };
            details.SetBounds(74, 42, 230, 50);
            var cancel = new StudioButton { Text = Locale.T("Giữ lại"), DialogResult = DialogResult.No,
                BackColor = surface, ForeColor = ink };
            cancel.SetBounds(81, 111, 104, 36);
            var confirm = new StudioButton { Text = Locale.T("Xóa"), DialogResult = DialogResult.Yes,
                BackColor = StudioTheme.Primary, ForeColor = StudioTheme.PrimaryText };
            confirm.SetBounds(194, 111, 104, 36);
            dialog.Controls.AddRange(new Control[] { tomato, title, details, cancel, confirm });
            dialog.AcceptButton = dialog.CancelButton = cancel;
            dialog.ActiveControl = cancel;
            if (dialog.ShowDialog(this) != DialogResult.Yes)
                return;
        }

        if (journal.DeleteDayRow(row.Date, row.Kind, row.Session))
            RefreshView();
        else
            MessageBox.Show(this, Locale.T("Không xóa được dòng này."), Program.AppName);
    }

    private void SelectDateRow(DateTime date, bool focus)
    {
        foreach (ListViewItem item in entries.Items)
        {
            if (item.Tag is DateTime && (DateTime)item.Tag == date)
            {
                monthSelection = date;
                heatmap.SelectedDate = date;
                entries.SelectedIndices.Clear();
                item.Selected = true;
                item.Focused = true;
                item.EnsureVisible();
                if (focus)
                    entries.Focus();
                return;
            }
        }
    }

    private void ShowYear(DateTime from, DateTime current, TimeSpan now)
    {
        var months = new YearActivityChart.Month[12];
        for (int i = 0; i < months.Length; i++)
        {
            DateTime date = from.AddMonths(i);
            bool future = date > current;
            Totals total = future ? new Totals() : Sum(date, date.AddMonths(1), current, now, false);
            months[i] = new YearActivityChart.Month
            {
                Date = date, Focus = total.Focus, Rest = total.Rest, Future = future,
                Current = date.Year == current.Year && date.Month == current.Month
            };
        }
        yearChart.ShowYear(months);
    }

    private void ShowMonthRows(List<MonthHeatmap.Day> cells)
    {
        int topRow = BeginRows();
        foreach (var cell in cells)
            AddRow(cell.Date.ToString("dd/MM/yyyy"),
                cell.Future ? "—" : Duration(cell.Focus),
                cell.Future ? "—" : Duration(cell.Rest), cell.Date);
        EndRows(topRow);
        if (monthSelection.HasValue)
            SelectDateRow(monthSelection.Value, false);
    }


    private int BeginRows()
    {
        int top = entries.Items.Count == 0 || entries.TopItem == null ? 0 : entries.TopItem.Index;
        entries.BeginUpdate();
        entries.Items.Clear();
        return top;
    }

    private void EndRows(int top)
    {
        if (top > 0 && top < entries.Items.Count)
            entries.TopItem = entries.Items[top];
        entries.EndUpdate();
    }


    private static string DailyStatusText(DailyStatus status)
    {
        switch (status)
        {
            case DailyStatus.Complete: return Locale.T("Hoàn tất");
            case DailyStatus.EndedEarly: return Locale.T("Kết thúc sớm");
            case DailyStatus.Imported: return Locale.T("Tổng từ bản trước");
            default: return Locale.T("Thời gian đã ghi");
        }
    }

    private void DrawDayHeader(object sender, DrawListViewColumnHeaderEventArgs e)
    {
        using (var baseColor = new SolidBrush(theme.Card))
        using (var line = new Pen(theme.Edge))
        {
            e.Graphics.FillRectangle(baseColor, e.Bounds);
            e.Graphics.DrawLine(line, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
        }
        TextRenderer.DrawText(e.Graphics, e.Header.Text, tableStrong, TableTextBounds(e.Bounds), theme.Muted,
            TableTextFlags | (e.ColumnIndex == 1 ? TextFormatFlags.Right : TextFormatFlags.Left));
    }

    private void DrawMonthHeader(object sender, DrawListViewColumnHeaderEventArgs e)
    {
        using (var baseColor = new SolidBrush(theme.Card))
        using (var line = new Pen(theme.Edge))
        {
            e.Graphics.FillRectangle(baseColor, e.Bounds);
            e.Graphics.DrawLine(line, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
        }
        TextRenderer.DrawText(e.Graphics, e.Header.Text, tableStrong, TableTextBounds(e.Bounds), theme.Muted,
            TableTextFlags | (e.ColumnIndex > 0 ? TextFormatFlags.Right : TextFormatFlags.Left));
    }

    private static readonly TextFormatFlags TableTextFlags = TextFormatFlags.NoPadding |
        TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis;

    private static Rectangle TableTextBounds(Rectangle cell)
    {
        int padding = Math.Max(8, cell.Height / 3);
        return Rectangle.Inflate(cell, -padding, 0);
    }

    private void DrawDayCell(object sender, DrawListViewSubItemEventArgs e)
    {
        var row = e.Item.Tag as DayRow;
        var bounds = TableTextBounds(e.Bounds);
        Color background = e.Item.Selected ? theme.Surface :
            e.ItemIndex % 2 == 0 ? theme.Card : theme.Background;

        using (var paper = new SolidBrush(background))
            e.Graphics.FillRectangle(paper, e.Bounds);

        if (row == null)
        {
            TextRenderer.DrawText(e.Graphics, e.SubItem.Text, Font, bounds, theme.Muted, TableTextFlags);
            return;
        }

        if (e.ColumnIndex == 2)
        {
            DrawStatusBadge(e.Graphics, bounds, e.SubItem.Text, row.Status);
            return;
        }

        if (e.ColumnIndex == 1)
        {
            TextRenderer.DrawText(e.Graphics, e.SubItem.Text, tableStrong, bounds, theme.Ink,
                TableTextFlags | TextFormatFlags.Right);
            return;
        }

        string type = row.Rest ? Locale.T("Nghỉ") : Locale.T("Tập trung");
        int square = Math.Max(5, bounds.Height / 5);
        using (var marker = new SolidBrush(row.Status == DailyStatus.Imported ? theme.Muted :
            row.Rest ? StudioTheme.Rest : StudioTheme.Focus))
            e.Graphics.FillRectangle(marker, bounds.Left, bounds.Top + (bounds.Height - square) / 2, square, square);
        bounds.X += square + 7;
        bounds.Width -= square + 7;
        if (row.Start.Length > 0)
        {
            int timeWidth = TextRenderer.MeasureText(e.Graphics, row.Start, Font, Size.Empty,
                TextFormatFlags.NoPadding).Width + 9;
            TextRenderer.DrawText(e.Graphics, row.Start, Font, new Rectangle(bounds.Left, bounds.Top,
                timeWidth, bounds.Height), theme.Muted, TableTextFlags);
            bounds.X += timeWidth;
            bounds.Width -= timeWidth;
        }
        TextRenderer.DrawText(e.Graphics, type, tableStrong, bounds, theme.Ink, TableTextFlags);
    }

    private void DrawMonthCell(object sender, DrawListViewSubItemEventArgs e)
    {
        DateTime date = e.Item.Tag is DateTime ? (DateTime)e.Item.Tag : DateTime.MinValue;
        bool future = date > Today;
        Color background = e.Item.Selected ? theme.Surface :
            e.ItemIndex % 2 == 0 ? theme.Card : theme.Background;
        using (var paper = new SolidBrush(background))
            e.Graphics.FillRectangle(paper, e.Bounds);

        Rectangle bounds = TableTextBounds(e.Bounds);
        if (e.ColumnIndex == 0)
        {
            TextRenderer.DrawText(e.Graphics, e.SubItem.Text, tableStrong, bounds,
                future ? theme.Muted : theme.Ink, TableTextFlags);

            if (date != DateTime.MinValue)
            {
                string weekday = Locale.Weekday(((int)date.DayOfWeek + 6) % 7);
                Size measured = TextRenderer.MeasureText(e.Graphics, weekday, chartType, Size.Empty,
                    TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
                int badgeHeight = Math.Min(bounds.Height - 4, chartType.Height + 6);
                int badgeWidth = measured.Width + 12;
                var badge = new Rectangle(e.Bounds.Right - Math.Max(8, e.Bounds.Height / 3) - badgeWidth,
                    e.Bounds.Top + (e.Bounds.Height - badgeHeight) / 2, badgeWidth, badgeHeight);
                StudioTheme.CardShape(e.Graphics, badge, badgeHeight / 2,
                    future ? theme.Background : theme.Surface, future ? theme.Background : theme.Surface);
                TextRenderer.DrawText(e.Graphics, weekday, chartType, Rectangle.Inflate(badge, -5, 0),
                    future ? theme.Muted : theme.Muted,
                    TableTextFlags | TextFormatFlags.HorizontalCenter);
            }
            return;
        }

        bool focus = e.ColumnIndex == 1;
        DrawMonthDuration(e.Graphics, e.Bounds, e.SubItem.Text, focus, future);
    }

    private void DrawMonthDuration(Graphics graphics, Rectangle cell, string label, bool focus, bool future)
    {
        Color fill = future ? theme.Surface : focus ? theme.FocusWash : theme.RestWash;
        Color text = future ? theme.Muted : focus ?
            (theme.Dark ? Color.FromArgb(255, 177, 201) : StudioTheme.Focus) :
            (theme.Dark ? StudioTheme.Mint : StudioTheme.MintText);
        Size measured = TextRenderer.MeasureText(graphics, label, tableStrong, Size.Empty,
            TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
        int height = Math.Min(cell.Height - 4, tableStrong.Height + 5);
        int width = Math.Min(cell.Width - 8, measured.Width + 18);
        if (height < 4 || width < 4)
            return;

        int right = cell.Right - Math.Max(8, cell.Height / 3);
        var badge = new Rectangle(right - width, cell.Top + (cell.Height - height) / 2, width, height);
        StudioTheme.CardShape(graphics, badge, height / 2, fill, fill);
        TextRenderer.DrawText(graphics, label, tableStrong, Rectangle.Inflate(badge, -8, 0), text,
            TableTextFlags | TextFormatFlags.HorizontalCenter);
    }

    private void DrawStatusBadge(Graphics graphics, Rectangle bounds, string label, DailyStatus status)
    {
        Color fill, text;
        switch (status)
        {
            case DailyStatus.Complete:
                fill = theme.RestWash;
                text = theme.Dark ? StudioTheme.Mint : StudioTheme.MintText;
                break;
            case DailyStatus.EndedEarly:
                fill = theme.Dark ? Color.FromArgb(71, 54, 33) : Color.FromArgb(255, 241, 204);
                text = theme.Dark ? Color.FromArgb(255, 222, 151) : Color.FromArgb(104, 69, 18);
                break;
            case DailyStatus.Imported:
                fill = theme.Dark ? Color.FromArgb(57, 54, 65) : Color.FromArgb(238, 235, 241);
                text = theme.Dark ? Color.FromArgb(230, 223, 237) : Color.FromArgb(83, 75, 93);
                break;
            default:
                fill = theme.Surface;
                text = theme.Ink;
                break;
        }

        int height = Math.Min(bounds.Height - 5, tableStrong.Height + 5);
        int width = Math.Min(bounds.Width, TextRenderer.MeasureText(graphics, label, tableStrong,
            Size.Empty, TextFormatFlags.NoPadding).Width + 16);
        if (height < 4 || width < 4)
            return;

        var pill = new Rectangle(bounds.Left, bounds.Top + (bounds.Height - height) / 2, width, height);
        StudioTheme.CardShape(graphics, pill, height / 2, fill, fill);
        TextRenderer.DrawText(graphics, label, tableStrong, Rectangle.Inflate(pill, -7, 0), text, TableTextFlags);
    }

    private enum DailyStatus { Complete, EndedEarly, Logged, Imported }

    private sealed class DayRow
    {
        internal string Start;
        internal DateTime Date;
        internal byte Kind;
        internal long Session, Ticks;
        internal bool Rest { get { return Kind == 2; } }
        internal DailyStatus Status;
    }

    private void AddRow(string first, string second, string third, object target)
    {
        entries.Items.Add(new ListViewItem(new[] { first, second, third }) { Tag = target });
    }

    private Totals Sum(DateTime from, DateTime to, DateTime current, TimeSpan now, bool includeGoals)
    {
        var total = new Totals();
        for (DateTime date = from; date < to && date <= current; date = date.AddDays(1))
        {
            var day = journal.GetDay(date, now, false);
            total.Focus += day.FocusTicks;
            total.Rest += day.RestTicks;
            total.FocusCount += day.FocusCount;
            total.RestCount += day.RestCount;
            if (!includeGoals)
                continue;
            long target = journal.Goal(date) * TimeSpan.TicksPerMinute;
            if (target == 0)
                continue;
            total.TargetDays++;
            if (day.FocusTicks >= target)
                total.Reached++;
            if (day.FocusTicks > target)
                total.Exceeded++;
        }
        return total;
    }

    private void SaveGoal()
    {
        int minutes;
        if (!goalMinutes.TryGetMinutes(out minutes) || minutes == 0)
        {
            MessageBox.Show(this, Locale.T("Nhập mục tiêu từ 00:01 đến 18:00, ví dụ 06:30."), Program.AppName);
            return;
        }

        if (!journal.SetGoal(Today, minutes))
        {
            MessageBox.Show(this, Locale.T("Chưa ghi được mục tiêu vào ổ đĩa."), Program.AppName);
            return;
        }

        goalMinutes.SetMinutes(minutes);
        goal.Text = Locale.T("Đã lưu");
        RefreshView();
    }

    internal static void VerifyGoalEditor(ActivityJournal journal)
    {
        using (var window = new JournalWindow(journal, delegate { return TimeSpan.Zero; }))
        {
            window.selected = window.Today;
            window.ChangeMode(1);
            window.goalMinutes.SetMinutes(480);
            window.SaveGoal();
            if (journal.Goal(window.Today) != 480 || window.goal.Text != Locale.T("Đã lưu"))
                Environment.Exit(48);

            MonthHeatmap.Verify();
            MonthPicker.Verify();
            var focusDate = new DateTime(2026, 12, 12, 0, 0, 0, DateTimeKind.Local);
            window.ranking.ShowRanking(journal.RankDays(focusDate, focusDate.AddDays(2), TimeSpan.Zero));
            if (!window.ranking.AccessibleDescription.StartsWith(
                    Locale.Weekday(6) + " · 13/12 00:09", StringComparison.Ordinal))
                Environment.Exit(84);
            using (var preview = new Bitmap(window.ranking.Width, window.ranking.Height))
                window.ranking.DrawToBitmap(preview, new Rectangle(Point.Empty, preview.Size));
            if (window.secondary.Text.Contains(Environment.NewLine) ||
                window.secondary.Text.Contains(Locale.T("Nghỉ")) ||
                window.secondary.Bottom >= window.chart.Top ||
                window.ranking.ContentBounds().Left < 10 || window.ranking.ContentBounds().Top < 6)
                Environment.Exit(80);
            if (BatteryChart.FilledPixels(0.5, 7, 16, 20) != 20 ||
                BatteryChart.FilledPixels(0.5, 8, 16, 20) != 0 ||
                BatteryChart.FilledPixels(0.03, 0, 16, 20) != 10)
                Environment.Exit(57);
            window.Scale(new SizeF(1.25f, 1.25f));
            window.ChangeMode(2);
            if (window.targetLabel.TextAlign != ContentAlignment.MiddleRight ||
                window.goalMinutes.Left - window.targetLabel.Right < 0 ||
                window.goalMinutes.Left - window.targetLabel.Right > 12 ||
                window.headline.Bounds.IntersectsWith(window.heatmap.Bounds) ||
                window.secondary.Bounds.IntersectsWith(window.heatmap.Bounds) ||
                window.entries.Top <= window.heatmap.Bottom)
                Environment.Exit(67);
            window.selected = new DateTime(2024, 2, 1);
            window.RefreshView();
            if (window.entries.Items.Count != 29)
                Environment.Exit(69);
            window.selected = window.Today;
            window.RefreshView();
            if (window.entries.Items.Count != DateTime.DaysInMonth(window.Today.Year, window.Today.Month))
                Environment.Exit(70);
            DateTime last = new DateTime(window.Today.Year, window.Today.Month, window.entries.Items.Count);
            window.SelectDateRow(last, false);
            window.RefreshView();
            if (window.heatmap.SelectedDate != last)
                Environment.Exit(71);
            var cachedMonthRow = window.entries.Items[0];
            window.ChangeMode(0);
            window.ChangeMode(2);
            if (!Object.ReferenceEquals(cachedMonthRow, window.entries.Items[0]) ||
                window.heatmap.SelectedDate != last)
                Environment.Exit(81);
            if (!journal.SetGoal(window.Today, 450))
                Environment.Exit(82);
            window.RefreshView();
            if (Object.ReferenceEquals(cachedMonthRow, window.entries.Items[0]) ||
                window.heatmap.SelectedDate != last)
                Environment.Exit(83);
            journal.SetGoal(window.Today, 480);
            if (window.entries.Columns[2].Text != Locale.T("Nghỉ") || window.secondary.Text.Contains("đạt"))
                Environment.Exit(58);
            window.selected = new DateTime(2024, 1, 1);
            window.ChangeMode(3);
            if (!window.yearChart.ActivateMonth(7) || window.viewMode != 2 ||
                window.selected != new DateTime(2024, 8, 1))
                Environment.Exit(72);
            YearActivityChart.Verify();
            window.selected = window.Today;
            window.ChangeMode(0);
            if (window.Font.Size < 11 || window.chart.Height >= 113 * window.ClientSize.Height / 472 ||
                window.entries.Top <= window.chart.Bottom || window.entries.Height < window.chart.Height)
                Environment.Exit(77);
            if (!window.headline.Text.Contains("08:00"))
                Environment.Exit(49);

            window.selected = focusDate.AddDays(1);
            window.ChangeMode(0);
            window.typeFilter.SelectedIndex = 1;
            window.durationSort = -1;
            window.RenderDayRows();
            if (window.dayEntries.Items.Count != 2 ||
                window.dayEntries.Items[0].SubItems[1].Text != "05:00" ||
                window.dayEntries.Items[1].SubItems[1].Text != "04:00")
                Environment.Exit(87);
            window.typeFilter.SelectedIndex = 2;
            window.statusFilter.SelectedIndex = (int)DailyStatus.EndedEarly + 1;
            if (window.dayEntries.Items.Count != 1 ||
                window.dayEntries.Items[0].SubItems[1].Text != "02:00" ||
                SessionDuration(TimeSpan.FromSeconds(37).Ticks) != "00:37" ||
                SessionDuration(TimeSpan.FromMinutes(90).Ticks) != "90:00")
                Environment.Exit(88);
        }
    }


    private void SetLabel(Label label, int x, int y, int width, int height, Color color)
    {
        label.SetBounds(x, y, width, height);
        label.ForeColor = color;
        Controls.Add(label);
    }

    private Button AddButton(string text, int x, int y, int width, int height, Action action)
    {
        var button = new StudioButton { Text = text, BackColor = surface, ForeColor = ink };
        button.FlatAppearance.BorderSize = 0;
        button.SetBounds(x, y, width, height);
        button.Click += delegate { action(); };
        Controls.Add(button);
        return button;
    }

    internal static DateTime PeriodStart(DateTime date, int view)
    {
        if (view == 1)
            return date.Date.AddDays(-((int)date.DayOfWeek + 6) % 7);
        if (view == 2)
            return new DateTime(date.Year, date.Month, 1);
        return view == 3 ? new DateTime(date.Year, 1, 1) : date.Date;
    }

    private static DateTime PeriodEnd(DateTime start, int view)
    {
        if (view == 1)
            return start.AddDays(7);
        if (view == 2)
            return start.AddMonths(1);
        return view == 3 ? start.AddYears(1) : start.AddDays(1);
    }

    internal static string Duration(long ticks)
    {
        long minutes = Math.Max(0, ticks) / TimeSpan.TicksPerMinute;
        return String.Format(System.Globalization.CultureInfo.InvariantCulture,
            "{0:00}:{1:00}", minutes / 60, minutes % 60);
    }

    internal static string SummaryUnit(long ticks)
    {
        return Locale.T("Giờ") + " · " +
            (Math.Max(0, ticks) / TimeSpan.TicksPerMinute).ToString("N0",
                Locale.English ? System.Globalization.CultureInfo.GetCultureInfo("en-US") :
                System.Globalization.CultureInfo.GetCultureInfo("vi-VN")) + Locale.T(" phút");
    }

    private void ShowFocusUnit(long ticks)
    {
        headlineUnit.Text = SummaryUnit(ticks);
        int spacing = Math.Max(8, ClientSize.Width / 52);
        int x = headline.Left + headline.PreferredWidth + spacing;
        int width = Math.Min(headlineUnit.PreferredWidth, headline.Width);
        int height = Math.Min(headline.Height, headlineUnit.Font.Height + 4);
        int y = headline.Top + (headline.Height - height) / 2;
        // Keep the month summary in one column beside the heatmap.
        if (viewMode == 2 || x + width > headline.Right)
        {
            x = headline.Left;
            y = headline.Bottom - Math.Max(3, headline.Height / 8);
        }
        headlineUnit.SetBounds(x, y, width, height);
        headlineUnit.BringToFront();
        headlineUnit.Show();
    }

    private static string SessionDuration(long ticks)
    {
        long seconds = Math.Max(0, ticks) / TimeSpan.TicksPerSecond;
        return String.Format(System.Globalization.CultureInfo.InvariantCulture,
            "{0:00}:{1:00}", seconds / 60, seconds % 60);
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        base.OnPaintBackground(e);
        if (chart == null || yearChart == null || ranking == null)
            return;

        if (viewMode == 3)
        {
            DrawPanel(e.Graphics, yearChart.Bounds);
            return;
        }

        if (viewMode < 2)
            DrawPanel(e.Graphics, viewMode == 0 ? Rectangle.Union(chart.Bounds, mascot.Bounds) : chart.Bounds);
        if (viewMode == 1)
            DrawPanel(e.Graphics, ranking.Bounds);
        else if (viewMode == 0)
            DrawPanel(e.Graphics, Rectangle.Union(dayTools.Bounds, dayEntries.Bounds));
        else
            DrawPanel(e.Graphics, entries.Bounds);
    }

    private void DrawPanel(Graphics graphics, Rectangle bounds)
    {
        int space = Math.Max(5, ClientSize.Width / 84);
        StudioTheme.CardShape(graphics, Rectangle.Inflate(bounds, space, space), space * 2,
            theme.Card, theme.Edge);
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
        {
            refresh.Dispose();
            summaryType.Dispose();
            chartType.Dispose();
            bodyType.Dispose();
            tableStrong.Dispose();
            dayRowHeight.Dispose();
        }
    }

    private struct Totals
    {
        internal long Focus, Rest;
        internal int FocusCount, RestCount, TargetDays, Reached, Exceeded;
    }

}

internal sealed class BatteryChart : Control
{
    internal struct Day
    {
        internal DateTime Date;
        internal long Focus, Rest;
        internal int Goal;
        internal bool Future;
    }

    private readonly Color ink, track;
    private readonly Color charged = StudioTheme.Rest;
    private readonly ToolTip detail = new ToolTip();
    private readonly Timer sparkle = new Timer { Interval = 900 };
    private Day[] week;
    private long focus;
    private int goal = GoalTimeInput.DefaultMinutes;
    private int hovered = -1;
    internal event Action<DateTime> DaySelected;

    internal BatteryChart(Color ink, Color track)
    {
        this.ink = ink;
        this.track = track;

        AccessibleName = Locale.T("Tiến độ mục tiêu tập trung");
        DoubleBuffered = true;
        sparkle.Tick += delegate { sparkle.Stop(); Invalidate(); };
    }

    internal void Celebrate()
    {
        sparkle.Start();
        Invalidate();
    }

    internal void ShowDay(long value, int target)
    {
        week = null;
        focus = value;
        goal = target;
        TabStop = false;
        Invalidate();
    }

    internal void ShowWeek(Day[] values)
    {
        week = values;
        TabStop = true;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        using (var background = new SolidBrush(track))
        using (var filled = new SolidBrush(charged))
        {
            if (week == null)
            {
                var bounds = new Rectangle(1, 7, Width - 25, Math.Max(18, Height * 5 / 12));
                PaintBattery(e.Graphics, bounds, 16, focus, goal, background, filled);
                e.Graphics.FillRectangle(background, bounds.Right + 2, bounds.Top + bounds.Height / 4, 5, bounds.Height / 2);
                string message = ProgressText(focus, goal);
                TextRenderer.DrawText(e.Graphics, message, Font, new Point(0, bounds.Bottom + 6), ink);
                if (sparkle.Enabled)
                {
                    int x = bounds.Right + 16;
                    e.Graphics.FillRectangle(filled, x + 4, bounds.Top + 1, 3, 11);
                    e.Graphics.FillRectangle(filled, x, bounds.Top + 5, 11, 3);
                    e.Graphics.FillRectangle(filled, x + 13, bounds.Top + 18, 4, 4);
                }
                return;
            }

            for (int i = 0; i < week.Length; i++)
            {
                var day = week[i];
                int cell = Width / 7;
                int width = Math.Max(13, cell / 2);
                int labelHeight = Math.Max(18, Font.Height + 2);
                var box = new Rectangle(i * cell + (cell - width) / 2, 6, width, Height - labelHeight * 2 - 13);
                e.Graphics.FillRectangle(background, box);
                if (!day.Future && day.Goal > 0)
                {
                    double charge = Math.Min(1, day.Focus / (double)(day.Goal * TimeSpan.TicksPerMinute));
                    int height = FilledPixels(charge, 0, 1, box.Height);
                    if (height > 0)
                        e.Graphics.FillRectangle(filled, box.Left, box.Bottom - height, box.Width, height);
                }
                string label = Locale.Weekday(i);
                TextRenderer.DrawText(e.Graphics, label, Font,
                    new Rectangle(i * cell, box.Bottom + 3, cell, labelHeight), ink, TextFormatFlags.HorizontalCenter);
                string value = day.Future ? "—" : day.Goal == 0 ? JournalWindow.Duration(day.Focus) :
                    Math.Min(999, (int)(day.Focus * 100.0 / (day.Goal * TimeSpan.TicksPerMinute))) + "%";
                TextRenderer.DrawText(e.Graphics, value, Font,
                    new Rectangle(i * cell, box.Bottom + 3 + labelHeight, cell, labelHeight), ink, TextFormatFlags.HorizontalCenter);
            }
        }
    }

    private void PaintBattery(Graphics graphics, Rectangle area, int cells, long ticks, int minutes,
        Brush background, Brush filled)
    {
        graphics.FillRectangle(background, area);
        if (minutes <= 0)
            return;
        double charge = Math.Min(1.0, ticks / (double)(minutes * TimeSpan.TicksPerMinute));
        for (int i = 0; i < cells; i++)
        {
            int a = i * area.Width / cells;
            int b = (i + 1) * area.Width / cells;
            var cell = new Rectangle(area.Left + a + 1, area.Top + 2, Math.Max(1, b - a - 2), area.Height - 4);
            using (var outline = new Pen(Color.FromArgb(100, ink)))
                graphics.DrawRectangle(outline, cell);
            int covered = FilledPixels(charge, i, cells, cell.Width);
            if (covered > 0)
                graphics.FillRectangle(filled, cell.Left, cell.Top, covered, cell.Height);
        }
    }


    internal static int FilledPixels(double charge, int index, int cells, int span)
    {
        double part = Math.Max(0, Math.Min(1, charge * cells - index));
        return part > 0 ? Math.Max(1, (int)Math.Round(part * span)) : 0;
    }


    private static string ProgressText(long ticks, int minutes)
    {
        long goalTicks = minutes * TimeSpan.TicksPerMinute;
        long diff = ticks - goalTicks;
        if (diff == 0)
            return Locale.T("100% · Đạt mục tiêu!");
        if (diff > 0)
            return Locale.T("100% · Vượt ") + JournalWindow.Duration(diff);
        int percent = (int)(ticks * 100.0 / goalTicks);
        return (percent == 0 && ticks > 0 ? "<1%" : percent + "%") + Locale.T(" · Còn ") + JournalWindow.Duration(-diff);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (week == null)
            return;
        int at = Math.Min(6, Math.Max(0, e.X * 7 / Math.Max(1, Width)));
        if (at == hovered)
            return;
        hovered = at;
        Day day = week[at];
        detail.SetToolTip(this, day.Future ? Locale.T("Chưa tới ngày này") :
            day.Date.ToString("dd/MM") + Locale.T(" · Tập trung ") + JournalWindow.Duration(day.Focus) +
            Locale.T(" · Nghỉ ") + JournalWindow.Duration(day.Rest) +
            (day.Goal > 0 ? Locale.T(" · Mục tiêu ") + JournalWindow.Duration(day.Goal * TimeSpan.TicksPerMinute) : ""));
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        if (week != null && DaySelected != null && e.Button == MouseButtons.Left)
            DaySelected(week[Math.Min(6, Math.Max(0, e.X * 7 / Math.Max(1, Width)))].Date);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (week != null && (keyData == Keys.Left || keyData == Keys.Right))
        {
            hovered = Math.Max(0, Math.Min(6, hovered + (keyData == Keys.Right ? 1 : -1)));
            AccessibleDescription = week[hovered].Date.ToString("dd/MM") + " · " + JournalWindow.Duration(week[hovered].Focus);
            return true;
        }
        if (week != null && hovered >= 0 && keyData == Keys.Enter && DaySelected != null)
        {
            DaySelected(week[hovered].Date);
            return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            sparkle.Dispose();
            detail.Dispose();
        }
        base.Dispose(disposing);
    }
}









internal sealed class WeeklyRankChart : Control
{
    private readonly Color ink, track;
    private readonly Color fill = StudioTheme.Focus;
    private List<ActivityJournal.RankedDay> rows = new List<ActivityJournal.RankedDay>();

    internal WeeklyRankChart(Color ink, Color track)
    {
        this.ink = ink;
        this.track = track;
        AccessibleName = Locale.T("Top 5 ngày học nhiều nhất");
        DoubleBuffered = true;
    }

    internal void ShowRanking(List<ActivityJournal.RankedDay> entries)
    {
        rows = entries;
        var summaries = new List<string>();
        foreach (var row in rows)
            summaries.Add(DayLabel(row.Date) + " " + JournalWindow.Duration(row.Ticks));
        AccessibleDescription = summaries.Count > 0 ? string.Join(", ", summaries) :
            Locale.T("Chưa có ngày tập trung nào trong tuần này.");
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        Rectangle content = ContentBounds();
        int rowHeight = content.Height / 6;
        var flags = TextFormatFlags.NoPadding | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine;
        using (var title = new Font(Font, FontStyle.Bold))
            TextRenderer.DrawText(e.Graphics, Locale.T("Top 5 ngày học nhiều nhất"), title,
                new Rectangle(content.Left, content.Top, content.Width, rowHeight), ink, flags);
        if (rows.Count == 0)
        {
            TextRenderer.DrawText(e.Graphics, Locale.T("Chưa có ngày tập trung nào trong tuần này."), Font,
                new Rectangle(content.Left, content.Top + rowHeight, content.Width, rowHeight), ink, flags);
            return;
        }

        int start = content.Left + content.Width * 30 / 100;
        int end = content.Left + content.Width * 80 / 100;
        long max = rows[0].Ticks;
        using (var background = new SolidBrush(track))
        using (var accent = new SolidBrush(fill))
        {
            for (int i = 0; i < rows.Count; i++)
            {
                var focus = rows[i];
                int top = content.Top + (i + 1) * rowHeight;
                string date = (i + 1) + ".  " + DayLabel(focus.Date);
                TextRenderer.DrawText(e.Graphics, date, Font, new Rectangle(content.Left, top, start - content.Left - 5, rowHeight), ink, flags);
                int barHeight = Math.Max(4, rowHeight / 2);
                int y = top + (rowHeight - barHeight) / 2;
                int width = Math.Max(1, (int)Math.Round((end - start) * focus.Ticks / (double)max));
                e.Graphics.FillRectangle(background, start, y, end - start, barHeight);
                e.Graphics.FillRectangle(accent, start, y, width, barHeight);
                TextRenderer.DrawText(e.Graphics, JournalWindow.Duration(focus.Ticks), Font,
                    new Rectangle(end + 10, top, content.Right - end - 10, rowHeight), ink, flags);
            }
        }
    }

    private static string DayLabel(DateTime date)
    {
        // The journal already grouped focus time by local calendar day.
        return Locale.Weekday(((int)date.DayOfWeek + 6) % 7) + " · " + date.ToString("dd/MM");
    }

    internal Rectangle ContentBounds()
    {
        return Rectangle.Inflate(ClientRectangle, -Math.Max(10, Width / 45), -Math.Max(6, Height / 24));
    }
}

internal sealed class MonthHeatmap : Control
{
    internal struct Day
    {
        internal DateTime Date;
        internal long Focus, Rest;
        internal int Target;
        internal bool Future, Today;
    }

    private enum Level { Future, Zero, Under, Met }
    private readonly string[] Labels = { Locale.T("Chưa có số liệu"), Locale.T("Không học"), Locale.T("Chưa đạt"), Locale.T("Đạt") };
    private static readonly Color[] Colors = {
        Color.FromArgb(190, 187, 195), Color.FromArgb(225, 109, 127),
        Color.FromArgb(232, 187, 91), Color.FromArgb(91, 177, 132)
    };
    private readonly Color ink;
    private readonly ToolTip tooltip = new ToolTip();
    private List<Day> days = new List<Day>();
    private int hovered = -1;
    internal event Action<DateTime> DaySelected;

    private DateTime? selectedDate;
    internal DateTime? SelectedDate
    {
        get { return selectedDate; }
        set
        {
            if (selectedDate == value)
                return;
            selectedDate = value;
            Invalidate();
        }
    }

    internal MonthHeatmap(Color ink)
    {
        this.ink = ink;
        AccessibleName = Locale.T("Lịch màu giờ tập trung theo tháng");
        DoubleBuffered = true;
    }

    internal void ShowMonth(List<Day> month)
    {
        if (days.Count != month.Count || days.Count > 0 && days[0].Date != month[0].Date)
        {
            hovered = -1;
            tooltip.SetToolTip(this, "");
        }
        days = month;
        Invalidate();
    }

    private static Level Classify(Day day)
    {
        if (day.Future)
            return Level.Future;
        if (day.Focus == 0)
            return Level.Zero;

        long target = (day.Target > 0 ? day.Target : GoalTimeInput.DefaultMinutes) * TimeSpan.TicksPerMinute;
        return day.Focus >= target ? Level.Met : Level.Under;
    }

    private static int GridLeft(int step) { return step * 2 + Math.Max(8, step / 2); }

    private Rectangle WeekdayRow(int row, int step)
    {
        return new Rectangle(0, (Height - step * 7) / 2 + row * step, step * 2, step);
    }

    private Rectangle Cell(Day day, int step)
    {
        int index = ((int)day.Date.AddDays(1 - day.Date.Day).DayOfWeek + 6) % 7 + day.Date.Day - 1;
        int gap = Math.Max(2, step / 5);
        int side = step - gap;
        var row = WeekdayRow(index % 7, step);
        return new Rectangle(GridLeft(step) + (index / 7) * step, row.Top + (row.Height - side) / 2, side, side);
    }

    private static int LegendLeft(int step)
    {
        return GridLeft(step) + step * 6 + Math.Max(14, step);
    }


    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        int step = Math.Max(1, Height / 7);
        using (var border = new Pen(ink))
        using (var brush = new SolidBrush(ink))
        {
            foreach (var day in days)
            {
                var level = Classify(day);
                var cell = Cell(day, step);
                brush.Color = Colors[(int)level];
                e.Graphics.FillRectangle(brush, cell);
                if (day.Date == selectedDate)
                {
                    border.Width = 2;
                    e.Graphics.DrawRectangle(border, cell);
                    border.Width = 1;
                }
                else if (day.Today)
                    e.Graphics.DrawRectangle(border, cell);
            }

            string[] weekdays = { Locale.Weekday(0), "", Locale.Weekday(2), "", Locale.Weekday(4), "", Locale.Weekday(6) };
            for (int row = 0; row < weekdays.Length; row++)
                if (weekdays[row].Length > 0)
                    TextRenderer.DrawText(e.Graphics, weekdays[row], Font,
                        WeekdayRow(row, step), ink,
                        TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
            int legend = LegendLeft(step);
            int legendGap = Math.Max(7, step / 2);
            int lineHeight = Height / 4;
            var order = new[] { Level.Met, Level.Under, Level.Zero, Level.Future };
            for (int i = 0; i < order.Length; i++)
            {
                int y = i * lineHeight;
                brush.Color = Colors[(int)order[i]];
                e.Graphics.FillRectangle(brush, legend, y + Math.Max(0, (lineHeight - step) / 2), step - 1, step - 1);
                TextRenderer.DrawText(e.Graphics, Labels[(int)order[i]], Font,
                    new Rectangle(legend + step + legendGap, y, Width - legend - step - legendGap, lineHeight),
                    ink, TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
            }
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        int index = IndexAt(e.Location);
        if (index == hovered)
            return;
        hovered = index;
        if (index < 0)
        {
            tooltip.SetToolTip(this, "");
            Cursor = Cursors.Default;
            return;
        }

        var day = days[index];
        string target = day.Target > 0 ? " / " + JournalWindow.Duration(day.Target * TimeSpan.TicksPerMinute) : "";
        tooltip.SetToolTip(this, day.Future ? day.Date.ToString("dd/MM") + Locale.T(" · Chưa tới ngày") :
            day.Date.ToString("dd/MM") + " · " + JournalWindow.Duration(day.Focus) +
            target + " · " + Labels[(int)Classify(day)] + (day.Today ? Locale.T(" · Hôm nay") : ""));
        Cursor = Cursors.Hand;
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        int index = IndexAt(e.Location);
        if (e.Button == MouseButtons.Left && index >= 0 && DaySelected != null)
            DaySelected(days[index].Date);
    }

    private int IndexAt(Point position)
    {
        int step = Math.Max(1, Height / 7);
        for (int i = 0; i < days.Count; i++)
            if (Cell(days[i], step).Contains(position))
                return i;
        return -1;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            tooltip.Dispose();
        base.Dispose(disposing);
    }

    internal static void Verify()
    {
        using (var heatmap = new MonthHeatmap(Color.Black))
        {
            heatmap.Size = new Size(378, 138);
            int step = heatmap.Height / 7;
            for (int i = 0; i < 7; i++)
            {
                var row = heatmap.WeekdayRow(i, step);
                var cell = heatmap.Cell(new Day { Date = new DateTime(2026, 6, 1 + i) }, step);
                if (cell.Left - row.Right < 8 ||
                    Math.Abs((row.Top + row.Bottom) - (cell.Top + cell.Bottom)) > 1 ||
                    LegendLeft(step) - (cell.Right + 5 * step) < 14)
                    Environment.Exit(87);
            }
        }

        var day = new Day { Target = 60 };
        if (Classify(day) != Level.Zero)
            Environment.Exit(62);
        day.Focus = TimeSpan.FromMinutes(59).Ticks;
        if (Classify(day) != Level.Under)
            Environment.Exit(63);
        day.Focus = TimeSpan.FromMinutes(60).Ticks;
        if (Classify(day) != Level.Met)
            Environment.Exit(64);
        day.Target = 0;
        if (Classify(day) != Level.Under)
            Environment.Exit(65);
        day.Future = true;
        if (Classify(day) != Level.Future)
            Environment.Exit(66);
    }
}




internal sealed class YearActivityChart : Control
{
    internal struct Month
    {
        internal DateTime Date;
        internal long Focus, Rest;
        internal bool Future, Current;
    }

    private readonly Color ink, muted, surface;
    private readonly Color focusColor = StudioTheme.Focus;
    private readonly Color restColor = StudioTheme.Rest;
    private readonly ToolTip detail = new ToolTip();
    private Month[] months = new Month[0];
    private long focusTotal, restTotal, ceiling;
    private int hovered = -1, keyboard = -1;

    internal YearActivityChart(Color ink, Color muted, Color surface)
    {
        this.ink = ink;
        this.muted = muted;
        this.surface = surface;
        AccessibleName = Locale.T("Tổng thời gian tập trung và nghỉ theo 12 tháng");
        TabStop = true;
        DoubleBuffered = true;
    }

    internal event Action<DateTime> MonthSelected;

    internal void ShowYear(Month[] values)
    {
        if (months.Length == 0 || values.Length == 0 || months[0].Date.Year != values[0].Date.Year)
            keyboard = hovered = -1;
        months = values;
        focusTotal = restTotal = 0;
        long peak = 0;
        foreach (var month in months)
        {
            focusTotal += month.Focus;
            restTotal += month.Rest;
            peak = Math.Max(peak, month.Focus + month.Rest);
        }
        ceiling = AxisCeiling(peak);
        AccessibleDescription = Locale.T("Tập trung ") + JournalWindow.Duration(focusTotal) +
            Locale.T(" · Nghỉ ") + JournalWindow.Duration(restTotal) + Locale.T(". Dùng phím mũi tên để chọn tháng, Enter để mở.");
        Invalidate();
    }

    private static long AxisCeiling(long peak)
    {
        double hours = peak / (double)TimeSpan.TicksPerHour;
        double step = 1;
        while (hours > 10 * step)
            step *= 10;
        double top = hours <= step ? step : hours <= step * 2 ? step * 2 : hours <= step * 5 ? step * 5 : step * 10;
        return (long)top * TimeSpan.TicksPerHour;
    }

    private int SidePadding
    {
        get { return Math.Max(12, Width / 36); }
    }

    private Rectangle Plot()
    {
        int inset = SidePadding;
        int axis = (int)(Width * 0.105);
        return new Rectangle(inset + axis, (int)(Height * 0.32),
            Math.Max(1, Width - inset * 2 - axis), (int)(Height * 0.48));
    }


    private static Rectangle Column(Rectangle plot, int index)
    {
        int left = plot.Left + index * plot.Width / 12;
        int right = plot.Left + (index + 1) * plot.Width / 12;
        return new Rectangle(left, plot.Top, right - left, plot.Height);
    }

    private static int BarHeight(long ticks, long scale, int maxHeight)
    {
        return (int)Math.Round(maxHeight * (ticks / (double)scale));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var graphics = e.Graphics;
        var plot = Plot();
        int inset = SidePadding;
        int half = (Width - inset * 2) / 2;
        int second = inset + half;
        int topInset = Math.Max(8, Height / 35);
        int keySize = Math.Max(8, Height / 36);
        var flags = TextFormatFlags.NoPadding | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine;
        using (var title = new Font("Segoe UI Semibold", 24))
        using (var focusBrush = new SolidBrush(focusColor))
        using (var restBrush = new SolidBrush(restColor))
        using (var track = new SolidBrush(surface))
        using (var baseline = new Pen(surface))
        using (var border = new Pen(muted))
        {
            TextRenderer.DrawText(graphics, JournalWindow.Duration(focusTotal), title,
                new Rectangle(inset, topInset, half - 6, plot.Top / 2), ink, flags);
            TextRenderer.DrawText(graphics, JournalWindow.Duration(restTotal), title,
                new Rectangle(second, topInset, half - 6, plot.Top / 2), ink, flags);
            int labelY = topInset + plot.Top / 2;
            graphics.FillRectangle(focusBrush, inset, labelY + 4, keySize, keySize);
            graphics.FillRectangle(restBrush, second, labelY + 4, keySize, keySize);
            TextRenderer.DrawText(graphics, Locale.T("Tập trung") + " · " + JournalWindow.SummaryUnit(focusTotal),
                Font, new Rectangle(inset + keySize + 6, labelY, half - keySize - 6, keySize + 9), muted, flags);
            TextRenderer.DrawText(graphics, Locale.T("Nghỉ"),
                Font, new Rectangle(second + keySize + 6, labelY, half - keySize - 6, keySize + 9), muted, flags);

            graphics.DrawLine(baseline, plot.Left, plot.Top, plot.Right, plot.Top);
            graphics.DrawLine(baseline, plot.Left, plot.Top + plot.Height / 2, plot.Right, plot.Top + plot.Height / 2);
            graphics.DrawLine(baseline, plot.Left, plot.Bottom, plot.Right, plot.Bottom);
            TextRenderer.DrawText(graphics, JournalWindow.Duration(ceiling), Font,
                new Rectangle(inset, plot.Top - 8, plot.Left - inset - 6, 17), muted, flags | TextFormatFlags.Right);
            TextRenderer.DrawText(graphics, JournalWindow.Duration(0), Font,
                new Rectangle(inset, plot.Bottom - 8, plot.Left - inset - 6, 17), muted, flags | TextFormatFlags.Right);

            for (int i = 0; i < months.Length; i++)
            {
                Month month = months[i];
                Rectangle col = Column(plot, i);
                if (!month.Future)
                {
                    int barWidth = Math.Max(2, col.Width * 2 / 3);
                    int x = col.Left + (col.Width - barWidth) / 2;
                    int focus = BarHeight(month.Focus, ceiling, plot.Height);
                    int combined = BarHeight(month.Focus + month.Rest, ceiling, plot.Height);
                    if (focus > 0)
                        graphics.FillRectangle(focusBrush, x, plot.Bottom - focus, barWidth, focus);
                    if (combined > focus)
                        graphics.FillRectangle(restBrush, x, plot.Bottom - combined, barWidth, combined - focus);
                    if (combined == 0)
                        graphics.FillRectangle(track, x, plot.Bottom - 2, barWidth, 2);
                    if (month.Current || i == hovered || (Focused && i == keyboard))
                    {
                        int outlineHeight = Math.Max(combined + 3, 8);
                        graphics.DrawRectangle(border, x - 2, plot.Bottom - outlineHeight,
                            barWidth + 3, outlineHeight + 1);
                    }
                }

                TextRenderer.DrawText(graphics, Locale.Month(i), Font,
                    new Rectangle(col.Left, plot.Bottom + 6, col.Width, Math.Max(20, Font.Height + 2)),
                    month.Future ? muted : ink, flags | TextFormatFlags.HorizontalCenter);
            }
            TextRenderer.DrawText(graphics, Locale.T("Chọn tháng để xem chi tiết"), Font,
                new Rectangle(plot.Left, plot.Bottom + Math.Max(32, Font.Height + 13), plot.Width, Math.Max(20, Font.Height + 2)), muted, flags | TextFormatFlags.HorizontalCenter);
        }
    }

    internal bool ActivateMonth(int index)
    {
        if (index < 0 || index >= months.Length || months[index].Future || MonthSelected == null)
            return false;
        MonthSelected(months[index].Date);
        return true;
    }

    private int HitMonth(Point position)
    {
        var plot = Plot();
        if (position.Y < plot.Top || position.Y >= plot.Bottom + 26)
            return -1;
        for (int i = 0; i < months.Length; i++)
        {
            var col = Column(plot, i);
            if (position.X >= col.Left && position.X < col.Right && !months[i].Future)
                return i;
        }
        return -1;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        int index = HitMonth(e.Location);
        if (hovered == index)
            return;
        hovered = index;
        Cursor = index < 0 ? Cursors.Default : Cursors.Hand;
        detail.SetToolTip(this, index < 0 ? "" : Describe(index));
        Invalidate();
    }

    private string Describe(int index)
    {
        var month = months[index];
        return Locale.T("Tháng ") + month.Date.Month + Locale.T(" · Tập trung ") + JournalWindow.Duration(month.Focus) +
            Locale.T(" · Nghỉ ") + JournalWindow.Duration(month.Rest);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        hovered = -1;
        Cursor = Cursors.Default;
        Invalidate();
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        if (e.Button == MouseButtons.Left)
            ActivateMonth(HitMonth(e.Location));
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (months.Length > 0 && (keyData == Keys.Left || keyData == Keys.Right))
        {
            int last = Array.FindLastIndex(months, delegate(Month item) { return !item.Future; });
            if (last >= 0)
            {
                keyboard = Math.Max(0, Math.Min(last, keyboard + (keyData == Keys.Right ? 1 : -1)));
                AccessibleDescription = Describe(keyboard);
                Invalidate();
            }
            return true;
        }
        if (keyData == Keys.Enter && ActivateMonth(keyboard))
            return true;
        return base.ProcessCmdKey(ref msg, keyData);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            detail.Dispose();
        base.Dispose(disposing);
    }

    internal static void Verify()
    {
        long hour = TimeSpan.TicksPerHour;
        if (AxisCeiling(hour * 23) != hour * 50 || BarHeight(hour * 20, hour * 50, 100) != 40 ||
            BarHeight(hour * 28, hour * 50, 100) != 56)
            Environment.Exit(73);
        using (var chart = new YearActivityChart(Color.Black, Color.Gray, Color.WhiteSmoke))
        {
            chart.Size = new Size(464, 347);
            var plot = chart.Plot();
            if (plot.Left <= chart.SidePadding || chart.Width - plot.Right < chart.SidePadding ||
                plot.Bottom >= chart.Height)
                Environment.Exit(79);
            var values = new Month[12];
            for (int i = 0; i < 12; i++)
                values[i] = new Month { Date = new DateTime(2026, i + 1, 1), Future = i > 7 };
            values[0].Focus = 5 * hour;
            values[1].Rest = hour;
            chart.ShowYear(values);
            DateTime opened = DateTime.MinValue;
            chart.MonthSelected += delegate(DateTime date) { opened = date; };
            Rectangle eighth = Column(chart.Plot(), 7);
            chart.OnMouseClick(new MouseEventArgs(MouseButtons.Left, 1, eighth.Left + 3, eighth.Top + 3, 0));
            if (opened.Month != 8 || chart.ActivateMonth(8) || chart.focusTotal != 5 * hour || chart.restTotal != hour)
                Environment.Exit(74);
        }
    }
}















internal sealed class MonthPicker : UserControl
{
    private readonly StudioTheme theme = new StudioTheme();
    private readonly Font compact = new Font("Segoe UI", 10);
    private readonly TextBox text = new TextBox
    {
        BorderStyle = BorderStyle.None, TextAlign = HorizontalAlignment.Center,
        AccessibleName = Locale.T("Chọn tháng và năm")
    };
    private readonly StudioButton previous, next;
    private DateTime value, maxDate;

    internal MonthPicker()
    {
        BackColor = theme.Background;
        text.BackColor = theme.Card;
        text.ForeColor = theme.Ink;
        text.Font = compact;
        text.MaxLength = 7;
        previous = Arrow("‹", Locale.T("Kỳ trước"), -1);
        next = Arrow("›", Locale.T("Kỳ sau"), 1);
        Controls.AddRange(new Control[] { previous, text, next });
        Resize += delegate { Arrange(); };
        text.Validating += delegate { Commit(); };
        text.KeyDown += delegate(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                Commit();
                e.SuppressKeyPress = true;
            }
            else if (e.KeyCode == Keys.Up || e.KeyCode == Keys.Down)
            {
                MoveMonths(e.KeyCode == Keys.Up ? 1 : -1);
                e.SuppressKeyPress = true;
            }
        };
        maxDate = DateTime.Today;
        Value = maxDate;
        Arrange();
    }

    internal DateTime MinDate { get { return new DateTime(2000, 1, 1); } }
    internal DateTime MaxDate
    {
        get { return maxDate; }
        set { maxDate = value.Date; Value = this.value; }
    }

    internal DateTime Value
    {
        get { return value; }
        set
        {
            var month = StartOfMonth(value);
            var maximum = StartOfMonth(maxDate);
            if (month < MinDate)
                month = MinDate;
            if (month > maximum)
                month = maximum;

            bool changed = this.value != month;
            this.value = month;
            text.Text = month.ToString("MM/yyyy", System.Globalization.CultureInfo.InvariantCulture);
            previous.Enabled = month > MinDate;
            next.Enabled = month < maximum;
            if (changed && ValueChanged != null)
                ValueChanged(this, EventArgs.Empty);
        }
    }

    internal event EventHandler ValueChanged;

    private static DateTime StartOfMonth(DateTime date)
    {
        return new DateTime(date.Year, date.Month, 1);
    }

    private StudioButton Arrow(string icon, string label, int direction)
    {
        var button = new StudioButton
        {
            Text = icon, AccessibleName = label, BackColor = theme.Surface,
            ForeColor = theme.Ink, CanvasColor = theme.Card, Font = compact, TabStop = false
        };
        button.Click += delegate { MoveMonths(direction); };
        return button;
    }

    private void Commit()
    {
        DateTime parsed;
        if (DateTime.TryParseExact(text.Text.Trim(), new[] { "MM/yyyy", "M/yyyy" },
            System.Globalization.CultureInfo.InvariantCulture,
            System.Globalization.DateTimeStyles.None, out parsed))
            Value = parsed;
        else
            Value = value;
    }

    private void MoveMonths(int direction)
    {
        Commit();
        Value = value.AddMonths(direction);
    }

    private void Arrange()
    {
        int inset = 3;
        int button = Math.Max(17, Height - inset * 2);
        int gap = 2;
        previous.SetBounds(inset, inset, button, Height - 2 * inset);
        text.SetBounds(previous.Right + gap, (Height - text.PreferredHeight) / 2,
            Math.Max(30, Width - 2 * (inset + button + gap)), text.PreferredHeight);
        next.SetBounds(Width - inset - button, inset, button, Height - 2 * inset);
    }

    protected override bool ScaleChildren { get { return false; } }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        base.OnPaintBackground(e);
        StudioTheme.CardShape(e.Graphics, new Rectangle(1, 1, Width - 3, Height - 3),
            Math.Max(5, Height / 3), theme.Card, theme.Edge);
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
            compact.Dispose();
    }

    internal static void Verify()
    {
        using (var picker = new MonthPicker())
        {
            picker.Size = new Size(112, 26);
            picker.MaxDate = new DateTime(2026, 12, 12);
            picker.text.Text = "01/2026";
            picker.Commit();
            picker.MoveMonths(-1);
            if (picker.Value != new DateTime(2025, 12, 1) || picker.text.Text != "12/2025")
                Environment.Exit(84);
            picker.text.Text = "12/2026";
            picker.Commit();
            picker.MoveMonths(1);
            if (picker.Value != new DateTime(2026, 12, 1))
                Environment.Exit(85);
            picker.Scale(new SizeF(1.25f, 1.25f));
            if (picker.previous.Right >= picker.text.Left || picker.text.Right >= picker.next.Left ||
                picker.next.Right >= picker.Width)
                Environment.Exit(86);
        }
    }
}





