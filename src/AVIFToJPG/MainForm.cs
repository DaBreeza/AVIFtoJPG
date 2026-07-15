using System.Windows.Forms;

namespace AVIFToJPG;

public sealed class MainForm : Form
{
    private readonly TextBox _log;
    private readonly Button _btnFind;
    private readonly Button _btnConvert;
    private readonly Label _status;

    private readonly string _root;
    private List<AvifGroup>? _found;
    private bool _busy;
    private bool _codecOk;

    public MainForm()
    {
        _root = GetPortableRoot();

        Text = "AVIF → JPG Converter";
        MinimumSize = new Size(620, 380);
        Size = new Size(860, 560);
        StartPosition = FormStartPosition.CenterScreen;
        Font = new Font("Segoe UI", 9F);

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(10),
            ColumnCount = 1,
            RowCount = 3
        };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        _status = new Label
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            Margin = new Padding(2, 0, 2, 6),
            Text = "Thư mục làm việc: " + _root
        };

        _log = new TextBox
        {
            Dock = DockStyle.Fill,
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Both,
            WordWrap = false,
            BackColor = Color.White,
            Font = new Font("Consolas", 9F),
            Margin = new Padding(2, 0, 2, 8)
        };

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            Margin = new Padding(2, 0, 2, 0)
        };

        _btnFind = new Button
        {
            Text = "Find AVIF",
            AutoSize = false,
            Size = new Size(140, 34),
            Margin = new Padding(0, 0, 8, 0)
        };
        _btnFind.Click += async (_, _) => await RunFindAsync();

        _btnConvert = new Button
        {
            Text = "Convert to JPG",
            AutoSize = false,
            Size = new Size(160, 34),
            Enabled = false
        };
        _btnConvert.Click += async (_, _) => await RunConvertAsync();

        buttons.Controls.Add(_btnFind);
        buttons.Controls.Add(_btnConvert);

        root.Controls.Add(_status, 0, 0);
        root.Controls.Add(_log, 0, 1);
        root.Controls.Add(buttons, 0, 2);
        Controls.Add(root);

        Load += (_, _) => Startup();
    }

    /// <summary>
    /// Directory of the .exe itself. Environment.ProcessPath is used rather than
    /// AppContext.BaseDirectory because single-file apps may extract elsewhere.
    /// </summary>
    private static string GetPortableRoot()
    {
        string? exe = Environment.ProcessPath;
        string? dir = exe is null ? null : Path.GetDirectoryName(exe);
        return string.IsNullOrEmpty(dir) ? Directory.GetCurrentDirectory() : dir;
    }

    private void Startup()
    {
        Log("AVIF → JPG Converter");
        Log("Thư mục làm việc: " + _root);
        Log(new string('-', 60));

        _codecOk = AvifConverter.CheckCodec(out string msg);
        Log(msg);

        if (!_codecOk)
        {
            _btnFind.Enabled = false;
            _btnConvert.Enabled = false;
            Log("");
            Log("Nút bị vô hiệu hoá vì không decode được AVIF.");
            return;
        }

        Log("");
        Log("Bấm [Find AVIF] để quét thư mục hiện tại và toàn bộ subfolder.");
    }

    // ---------------- Find ----------------

    private async Task RunFindAsync()
    {
        if (_busy) return;
        SetBusy(true);
        _found = null;
        _btnConvert.Enabled = false;

        Log("");
        Log(new string('=', 60));
        Log($"[{DateTime.Now:HH:mm:ss}] Bắt đầu quét...");

        var progress = new Progress<string>(Log);
        List<AvifGroup> groups;

        try
        {
            groups = await Task.Run(() =>
                AvifScanner.Scan(_root, s => ((IProgress<string>)progress).Report(s)));
        }
        catch (Exception ex)
        {
            Log($"[LỖI] Quét thất bại: {ex.GetType().Name}: {ex.Message}");
            SetBusy(false);
            return;
        }

        int totalFiles = groups.Sum(g => g.Files.Count);

        if (totalFiles == 0)
        {
            Log("Không tìm thấy ảnh AVIF nào. (folder tên 'Converted' đã bị loại trừ khỏi quét)");
            _found = null;
            SetBusy(false);
            return;
        }

        Log($"Scan thấy {totalFiles} ảnh AVIF trong {groups.Count} thư mục:");
        foreach (var g in groups)
            Log($"  {g.Files.Count,5} ảnh  —  {AvifScanner.Rel(_root, g.Folder)}");

        Log("");
        Log("Bấm [Convert to JPG] để chuyển đổi.");

        _found = groups;
        SetBusy(false);
        _btnConvert.Enabled = true;
    }

    // ---------------- Convert ----------------

    private async Task RunConvertAsync()
    {
        if (_busy || _found is null) return;

        var groups = _found;
        SetBusy(true);

        Log("");
        Log(new string('=', 60));
        Log($"[{DateTime.Now:HH:mm:ss}] Bắt đầu convert (JPG quality {AvifConverter.JpegQuality}, nền trắng)...");

        var progress = new Progress<string>(Log);
        var report = (IProgress<string>)progress;

        (int ok, int fail) totals = (0, 0);

        try
        {
            totals = await Task.Run(() =>
            {
                int okAll = 0, failAll = 0;

                foreach (var g in groups)
                {
                    string outDir = Path.Combine(g.Folder, AvifScanner.ConvertedFolderName);
                    int ok = 0;

                    foreach (string f in g.Files)
                    {
                        var r = AvifConverter.ConvertFile(f, outDir);

                        foreach (string w in r.Warnings)
                            report.Report($"    [CẢNH BÁO] {Path.GetFileName(f)}: {w}");

                        if (r.Success)
                        {
                            ok++;
                            okAll++;
                        }
                        else
                        {
                            failAll++;
                            report.Report($"    [LỖI] {Path.GetFileName(f)}: {r.Error}");
                        }
                    }

                    report.Report($"  Đã convert {ok}/{g.Files.Count} ảnh của thư mục {AvifScanner.Rel(_root, g.Folder)}");
                }

                return (okAll, failAll);
            });
        }
        catch (Exception ex)
        {
            Log($"[LỖI] Convert thất bại: {ex.GetType().Name}: {ex.Message}");
            SetBusy(false);
            return;
        }

        Log("");
        Log($"[{DateTime.Now:HH:mm:ss}] Xong. Thành công {totals.ok}, lỗi {totals.fail}, tổng {totals.ok + totals.fail}.");
        Log("Kết quả nằm trong folder 'Converted' của từng thư mục. File .avif gốc được giữ nguyên.");
        Log("Bấm [Find AVIF] để quét lại nếu muốn convert tiếp.");

        // Force a re-scan: the cached list is now stale.
        _found = null;
        SetBusy(false);
        _btnConvert.Enabled = false;
    }

    // ---------------- Helpers ----------------

    private void SetBusy(bool busy)
    {
        _busy = busy;
        _btnFind.Enabled = !busy && _codecOk;
        _btnConvert.Enabled = !busy && _codecOk && _found is not null;
        UseWaitCursor = busy;
        _status.Text = busy ? "Đang xử lý..." : "Thư mục làm việc: " + _root;
    }

    private void Log(string line)
    {
        if (_log.IsHandleCreated && _log.InvokeRequired)
        {
            _log.BeginInvoke(new Action<string>(Log), line);
            return;
        }

        _log.AppendText(line + Environment.NewLine);
    }
}
