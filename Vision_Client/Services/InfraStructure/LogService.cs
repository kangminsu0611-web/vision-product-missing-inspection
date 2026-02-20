using System;
using System.Collections.ObjectModel;
using System.Windows.Threading;
using Vision_Client.Models.UI;

namespace Vision_Client.Services
{
    /// <summary>
    /// 로그 서비스 (싱글톤)
    /// </summary>
    public class LogService
    {
        private static LogService? _instance;
        private static readonly object _lock = new object();

        public static LogService Instance
        {
            get
            {
                if (_instance == null)
                {
                    lock (_lock)
                    {
                        if (_instance == null)
                        {
                            _instance = new LogService();
                        }
                    }
                }
                return _instance;
            }
        }

        private ObservableCollection<LogEntry> _logs;
        private readonly int _maxLogCount = 1000; // 최대 로그 개수
        private readonly Dispatcher _dispatcher;

        public ObservableCollection<LogEntry> Logs => _logs;

        private LogService()
        {
            _logs = new ObservableCollection<LogEntry>();
            _dispatcher = Dispatcher.CurrentDispatcher;
        }

        /// <summary>
        /// 로그 추가
        /// </summary>
        public void AddLog(LogLevel level, string message)
        {
            _dispatcher.Invoke(() =>
            {
                var logEntry = new LogEntry(level, message);
                _logs.Add(logEntry);

                // 최대 개수 초과 시 오래된 로그 제거
                while (_logs.Count > _maxLogCount)
                {
                    _logs.RemoveAt(0);
                }

                // 콘솔에도 출력
                Console.WriteLine($"[{level}] {logEntry.FormattedMessage}");
                System.Diagnostics.Debug.WriteLine($"[{level}] {logEntry.FormattedMessage}");
            });
        }

        /// <summary>
        /// 정보 로그
        /// </summary>
        public void Info(string message)
        {
            AddLog(LogLevel.Info, message);
        }

        /// <summary>
        /// 경고 로그
        /// </summary>
        public void Warning(string message)
        {
            AddLog(LogLevel.Warning, message);
        }

        /// <summary>
        /// 에러 로그
        /// </summary>
        public void Error(string message)
        {
            AddLog(LogLevel.Error, message);
        }

        /// <summary>
        /// 성공 로그
        /// </summary>
        public void Success(string message)
        {
            AddLog(LogLevel.Success, message);
        }

        /// <summary>
        /// 로그 초기화
        /// </summary>
        public void Clear()
        {
            _dispatcher.Invoke(() =>
            {
                _logs.Clear();
            });
        }
    }
}
