using System;
using System.IO;
using System.Text;

public enum LogLevel
{
    Trace, Debug, Info, Warning, Error, Critical
}

public sealed class Logger : IDisposable
{
    private readonly object _sync = new object();
    private readonly string _logDir;
    private readonly string _appName;
    private readonly bool _alsoConsole;
    private StreamWriter? _writer;
    private DateOnly _currentDate;

    public LogLevel MinimumLevel { get; set; } = LogLevel.Info;

    public Logger(string appName = "app", string logDir = "logs", bool alsoConsole = true)
    {
        _appName = appName;
        _logDir = logDir;
        _alsoConsole = alsoConsole;

        Directory.CreateDirectory(_logDir);

        _currentDate = DateOnly.FromDateTime(DateTime.Now);
        _writer = CreateWriterForDate(_currentDate);
    }

    public void Trace(string msg) => Write(LogLevel.Trace, msg);
    public void Debug(string msg) => Write(LogLevel.Debug, msg);
    public void Info(string msg) => Write(LogLevel.Info, msg);
    public void Warning(string msg) => Write(LogLevel.Warning, msg);
    public void Error(string msg) => Write(LogLevel.Error, msg);
    public void Critical(string msg) => Write(LogLevel.Critical, msg);

    public void Error(Exception ex, string msg)
        => Write(LogLevel.Error, msg + Environment.NewLine + ex.ToString());

    private void Write(LogLevel level, string message)
    {
        if (level < MinimumLevel) return;

        var now = DateTime.Now;
        var line = $"{now:yyyy-MM-dd HH:mm:ss.fff} [{level}] [pid:{Environment.ProcessId}] {message}";

        lock (_sync)
        {
            try
            {
                // 日付が変わったら自動ローテーション
                var today = DateOnly.FromDateTime(now);
                if (today != _currentDate)
                {
                    _writer?.Dispose();
                    _currentDate = today;
                    _writer = CreateWriterForDate(_currentDate);
                }

                _writer!.WriteLine(line);
                _writer.Flush(); // 実務では「落ちても残す」方が優先（速度より信頼性）
            }
            catch (Exception logEx)
            {
                // ログ失敗でアプリを落とさない
                if (_alsoConsole)
                {
                    Console.ForegroundColor = ConsoleColor.Magenta;
                    Console.WriteLine($"[LOGGER-FAIL] {logEx.Message}");
                    Console.ResetColor();
                }
            }
        }

        // Console 出力（色分け）
        if (_alsoConsole)
        {
            var original = Console.ForegroundColor;
            Console.ForegroundColor = level switch
            {
                LogLevel.Warning => ConsoleColor.Yellow,
                LogLevel.Error => ConsoleColor.Red,
                LogLevel.Critical => ConsoleColor.DarkRed,
                _ => original
            };
            Console.WriteLine(line);
            Console.ForegroundColor = original;
        }
    }

    private StreamWriter CreateWriterForDate(DateOnly date)
    {
        var path = Path.Combine(_logDir, $"{_appName}-{date:yyyy-MM-dd}.log");
        // UTF-8 (BOMなし) で統一
        return new StreamWriter(path, append: true, encoding: new UTF8Encoding(encoderShouldEmitUTF8Identifier: false))
        {
            AutoFlush = false
        };
    }

    public void Dispose()
    {
        lock (_sync)
        {
            _writer?.Dispose();
            _writer = null;
        }
    }
}

class Program
{
    static void Main()
    {
        using var logger = new Logger(appName: "LoggerApp", logDir: "logs", alsoConsole: true)
        {
            MinimumLevel = LogLevel.Debug
        };

        logger.Info("アプリケーション開始");

        try
        {
            logger.Debug("データ処理を開始します");
            int result = 100 / 10;
            logger.Info($"計算結果: {result}");

            logger.Warning("メモリ使用量が80%を超えています（サンプル）");

            // わざと例外（確認用）
            // int error = 100 / 0;
        }
        catch (Exception ex)
        {
            logger.Error(ex, "例外が発生しました");
        }

        logger.Info("アプリケーション終了");
        Console.WriteLine("logs フォルダ配下のログファイルを確認してください。");
    }
}