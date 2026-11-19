using System;
using System.Diagnostics;
using System.IO;
using System.Text;

namespace TrainCrewMonitor.Common
{
    /// <summary>
    /// ログ出力クラス
    /// </summary>
    public static class Logger
    {
        private static readonly object lockObject = new object();
        private static readonly string filePath = Path.Combine(AppContext.BaseDirectory, $"{AppInfo.Name}_Error.log");
        private static string lastErrorText;

        /// <summary>
        /// 情報ログ出力メソッド (デバッグ出力のみ)
        /// </summary>
        /// <param name="message">メッセージ</param>
        public static void Info(string message)
        {
            Debug.WriteLine(Format("INFO", message));
        }

        /// <summary>
        /// エラーログ出力メソッド (ファイル出力, 同じ例外が連続した場合は2回目以降を出力しない)
        /// </summary>
        /// <param name="message">メッセージ</param>
        /// <param name="ex">発生した例外 (ない場合はnull)</param>
        public static void Error(string message, Exception ex)
        {
            string text = ex != null ? $"{message}: {ex.GetType().Name}: {ex.Message}" : message;
            lock (lockObject)
            {
                // 同じ例外が連続した場合は出力しない
                if (ex != null && text == lastErrorText) { return; }
                lastErrorText = ex != null ? text : null;
                Write(Format("ERROR", ex != null ? $"{text}{Environment.NewLine}{ex.StackTrace}" : text));
            }
        }

        /// <summary>
        /// ログ書式化メソッド
        /// </summary>
        /// <param name="level">ログレベル</param>
        /// <param name="text">出力内容</param>
        /// <returns>日時・ログレベル付きの出力内容</returns>
        private static string Format(string level, string text)
        {
            return $"{DateTime.Now:yyyy/MM/dd HH:mm:ss.fff} [{level}] {text}";
        }

        /// <summary>
        /// ログファイル書き込みメソッド
        /// </summary>
        /// <param name="line">出力内容</param>
        private static void Write(string line)
        {
            Debug.WriteLine(line);
            try
            {
                File.AppendAllText(filePath, line + Environment.NewLine, Encoding.UTF8);
            }
            catch
            {
                // ログ出力の失敗ではアプリを停止させない
            }
        }
    }
}
