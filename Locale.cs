using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

internal static class Locale
{
    internal static bool English { get; private set; }

    private static readonly Dictionary<string, string> EnglishText = new Dictionary<string, string>
    {
        { " · Chưa tới ngày", " · Upcoming" },
        { " · Còn ", " · Left: " },
        { " · Hôm nay", " · Today" },
        { " · Mục tiêu ", " · Goal " },
        { " · Nghỉ ", " · Break " },
        { " · Nghỉ", " · Break" },
        { " · Tập trung ", " · Focus " },
        { " · Tập trung", " · Focus" },
        { " (tạm dừng)", " (paused)" },
        { " lượt", " breaks" },
        { " ngày đạt · ", " days met · " },
        { " ngày vượt", " days exceeded" },
        { " phiên · ", " sessions · " },
        { " hoàn tất · Nghỉ ", " done · Break " },
        { " phiên", " sessions" },
        { " phút", " min" },
        { ". Dùng phím mũi tên để chọn tháng, Enter để mở.", ". Use arrows to select a month, Enter to open." },
        { "Không học", "No focus" },
        { "01 · Toàn mặt", "01 · Solid" },
        { "02 · Chia đôi", "02 · Split" },
        { "05 · Viền mảnh", "05 · Outline" },
        { "06 · Nhãn gập góc", "06 · Fold" },
        { "10 phút", "10 min" },
        { "100% · Đạt mục tiêu!", "100% · Goal met" },
        { "100% · Vượt ", "100% · Over by " },
        { "15 phút", "15 min" },
        { "Bắt đầu / Tiếp tục", "Start / Resume" },
        { "Bắt đầu nghỉ", "Start break" },
        { "Bắt đầu tập trung", "Start focus" },
        { "Bỏ qua nghỉ", "Skip break" },
        { "Nghỉ giữa phiên", "Take a break" },
        { "Giờ nghỉ (phút)", "Break (minutes)" },
        { "Tiếp tục tập trung", "Resume focus" },
        { "Phiên tập trung sẽ được giữ lại.", "Your focus session will be saved." },
        { "Bắt đầu", "Start" },
        { "Chọn giờ nghỉ", "Choose a break" },
        { "Chọn tháng để xem chi tiết", "Select a month" },
        { "Chọn tháng và năm", "Select month and year" },
        { "Chưa có buổi tập trung được ghi chi tiết.", "No sessions recorded." },
        { "Chưa có ngày tập trung nào trong tuần này.", "No focus time recorded this week." },
        { "Chưa có lượt nào", "No sessions yet" },
        { "Không có dòng khớp bộ lọc", "No matching sessions" },
        { "Mọi loại", "All types" },
        { "Mọi trạng thái", "All statuses" },
        { "Lọc loại", "Filter by type" },
        { "Thêm phiên", "Add session" },
        { "Sửa phiên", "Edit session" },
        { "Sửa", "Edit" },
        { "Sửa phiên đã chọn", "Edit selected session" },
        { "Hủy", "Cancel" },
        { "Loại phiên", "Session type" },
        { "Bắt đầu (HH:mm)", "Start (HH:mm)" },
        { "Nhập giờ bắt đầu dạng HH:mm.", "Enter the start time as HH:mm." },
        { "Nhập thời lượng dạng phút:giây, ví dụ 45:30.", "Enter minutes:seconds, e.g. 45:30." },
        { "Phiên phải nằm trong ngày này và đã kết thúc.", "The session must have ended and fit within this day." },
        { "Không lưu được phiên. Thử lại nhé.", "Could not save the session. Try again." },
        { "Lọc trạng thái", "Filter by status" },
        { "Xóa", "Delete" },
        { "Xóa dòng đã chọn", "Delete selected row" },
        { "Xóa dòng này?", "Delete this row?" },
        { "Giữ lại", "Keep it" },
        { "Không xóa được dòng này.", "Could not delete this row." },
        { "Chưa có số liệu", "Upcoming" },
        { "Chưa đạt", "Below goal" },
        { "Chưa ghi được mục tiêu vào ổ đĩa.", "Could not save goal." },
        { "Chưa lưu được mục tiêu. Thử lại nhé.", "Could not save goal. Try again." },
        { "Chưa tới ngày này", "Upcoming" },
        { "Có thể đóng bảng. Giờ nghỉ vẫn chạy.", "Break continues if you close this." },
        { "Cuộn hoặc bấm −/+ để chỉnh 30 phút.", "Scroll or use −/+ for 30 min steps." },
        { "Đã cập nhật thời lượng.", "Duration updated." },
        { "Đã lưu cho phiên sau.", "Saved for next session." },
        { "Đã lưu", "Saved" },
        { "Đã tạm dừng nghỉ", "Break paused" },
        { "Đang chọn", "Selected" },
        { "Đang nghỉ", "On a break" },
        { "Đang tạm dừng", "Paused" },
        { "Đang tập trung", "Focusing" },
        { "Đặt ", "Set " },
        { "Đặt lại", "Reset" },
        { "Đặt mục tiêu", "Set goal" },
        { "Để sau", "Later" },
        { "Đóng bảng điều khiển", "Close timer" },
        { "Giảm ", "Subtract " },
        { "Giờ", "Hours" },
        { "Hết giờ nghỉ", "Break ended" },
        { "Hết giờ tập trung · Chọn thời gian nghỉ", "Focus ended · Pick a break" },
        { "Hết giờ tập trung", "Focus ended" },
        { "Hoàn tất", "Complete" },
        { "Hôm nay · ", "Today · " },
        { "Kết thúc nghỉ", "End break" },
        { "Kết thúc sớm", "Ended early" },
        { "Không lưu được. Thử lại.", "Could not save. Try again." },
        { "Kỳ sau", "Next period" },
        { "Kỳ trước", "Previous period" },
        { "Lịch màu giờ tập trung theo tháng", "Monthly focus heatmap" },
        { "Lượt trong ngày", "Sessions" },
        { "Lưu mục tiêu từ hôm nay", "Save goal from today" },
        { "Lưu", "Save" },
        { "Mặt đồng hồ", "Clock face" },
        { "Mở đồng hồ", "Open timer" },
        { "Cách hiện đồng hồ trên thanh tác vụ…", "How to show the timer on the taskbar…" },
        { "Mở mũi tên ^ cạnh đồng hồ Windows rồi kéo icon số đếm của Minimal Pomodoro ra ngoài, cạnh Wi-Fi và pin.", "Open the ^ menu next to the Windows clock and drag the Minimal Pomodoro countdown out next to Wi-Fi and battery." },
        { "Bạn muốn mở Cài đặt thanh tác vụ để bật biểu tượng trong phần khay hệ thống?", "Open Taskbar settings to turn on the icon in the system tray section?" },
        { "Khởi động cùng Windows", "Start with Windows" },
        { "Không lưu được cài đặt tự khởi động.", "Could not save the startup setting." },
        { "Bấm chuột phải vào thanh tác vụ, chọn Cài đặt thanh tác vụ rồi bật Minimal Pomodoro trong phần biểu tượng khay hệ thống.", "Right-click the taskbar, open Taskbar settings, and turn on Minimal Pomodoro in the system tray icons section." },
        { "Mục tiêu học hôm nay là gì?", "What’s your focus goal?" },
        { "Mục tiêu", "Goal" },
        { "Năm", "Year" },
        { "Ngày", "Day" },
        { "Nghỉ ", "Break " },
        { "Nghỉ 5 phút", "5 min break" },
        { "Nghỉ", "Break" },
        { "Nhập mục tiêu từ 00:01 đến 18:00, ví dụ 06:30.", "Enter 00:01–18:00, e.g. 06:30." },
        { "Nhập mục tiêu từ 00:01 đến 18:00.", "Enter 00:01–18:00." },
        { "Nhập từ 1 đến 99 phút.", "Enter 1–99 min." },
        { "Nhật ký · ", "Journal · " },
        { "Nhật ký", "Journal" },
        { "Phút", "Minutes" },
        { "Sẵn sàng", "Ready" },
        { "Số phút nghỉ tùy chỉnh", "Custom break in minutes" },
        { "Tạm dừng", "Pause" },
        { "Tăng ", "Add " },
        { "Tập trung ", "Focus " },
        { "Tập trung", "Focus" },
        { "Tháng ", "Month " },
        { "Tháng", "Month" },
        { "Thoát", "Quit" },
        { "Thời gian còn lại", "Time left" },
        { "Thời gian đã ghi", "Logged" },
        { "Thời lượng (phút)", "Duration (min)" },
        { "Thời lượng (phút:giây)", "Duration (min:sec)" },
        { "Thời lượng tính bằng phút", "Duration in minutes" },
        { "Thời lượng", "Duration" },
        { "Thử âm báo", "Test sounds" },
        { "Tiến độ mục tiêu tập trung", "Focus goal progress" },
        { "Tiếp tục", "Resume" },
        { "Tổng thời gian tập trung và nghỉ theo 12 tháng", "Focus and break time by month" },
        { "Tổng từ bản trước", "Imported total" },
        { "Top 5 buổi tập trung", "Top 5 focus sessions" },
        { "Top 5 ngày học nhiều nhất", "Top 5 focus days" },
        { "Trạng thái", "Status" },
        { "Tuần", "Week" },
        { "Tùy chỉnh", "Custom" },
        { "Đạt", "Goal met" },
        { "Chưa tới ngày", "Upcoming" },
    };

    internal static string T(string vietnamese)
    {
        string value;
        return English && EnglishText.TryGetValue(vietnamese, out value) ? value : vietnamese;
    }

    internal static void Load(string path)
    {
        try { English = File.ReadAllText(path).Trim() == "en"; }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    internal static void Save(string path, bool english)
    {
        English = english;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, English ? "en" : "vi");
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    internal static string Sessions(int count)
    {
        return count + (English ? (count == 1 ? " session" : " sessions") : " phiên");
    }

    internal static string Breaks(int count)
    {
        return count + (English ? (count == 1 ? " break" : " breaks") : " lượt");
    }

    internal static string Weekday(int index)
    {
        if (!English)
            return index == 6 ? "CN" : "T" + (index + 2);
        return CultureInfo.InvariantCulture.DateTimeFormat.GetAbbreviatedDayName((DayOfWeek)((index + 1) % 7));
    }

    internal static string Month(int index)
    {
        return English ? CultureInfo.InvariantCulture.DateTimeFormat.GetAbbreviatedMonthName(index + 1) : "T" + (index + 1);
    }
    internal static void Verify()
    {
        string path = Path.Combine(Path.GetTempPath(), "minimal-locale-" + Guid.NewGuid().ToString("N") + ".txt");
        try
        {
            Save(path, true);
            if (T("Nhật ký") != "Journal" || T("Tạm dừng") != "Pause" || Sessions(1) != "1 session" || Breaks(2) != "2 breaks" ||
                JournalWindow.Duration(TimeSpan.FromHours(4.5).Ticks) != "04:30" || Weekday(0) != "Mon")
                Environment.Exit(75);

            Save(path, false);
            File.WriteAllText(path, "en");
            Load(path);
            if (!English || Month(11) != "Dec")
                Environment.Exit(76);
        }
        finally
        {
            English = false;
            if (File.Exists(path))
                File.Delete(path);
        }
    }
}






