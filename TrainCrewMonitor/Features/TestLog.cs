using System;
using System.Globalization;
using System.IO;
using System.Text;
using TrainCrew;
using TrainCrewMonitor.Features.Tasc;

namespace TrainCrewMonitor.Features
{
    /// <summary>
    /// 動作確認用ログ出力クラス
    /// (確認完了後は本クラスと呼び出し箇所を削除する)
    /// </summary>
    public static class TestLog
    {
        /// <summary>
        /// 定周期出力の間隔[ms] (TASC制動中は毎周期出力)
        /// </summary>
        private static readonly double intervalMs = 200.0;

        /// <summary>
        /// 出力列名
        /// </summary>
        private static readonly string[] header = new string[]
        {
            "時刻", "イベント", "車種", "両数", "次駅", "停車種別", "残距離[m]",
            "速度[km/h]", "停車P[km/h]", "減速度[km/h/s]", "平均勾配[‰]",
            "TASCフェーズ", "TASCノッチ", "SAP圧[kPa]", "保持段", "判定方式", "レバーサ",
        };

        /// <summary>
        /// ログファイル
        /// </summary>
        private static StreamWriter writer = null;

        /// <summary>
        /// ログ出力失敗判定 (失敗後は出力しない)
        /// </summary>
        private static bool isFailed = false;

        /// <summary>
        /// 前回の定周期出力時刻
        /// </summary>
        private static DateTime lastWriteTime = DateTime.MinValue;

        /// <summary>
        /// 一時保存用TASC動作フェーズ
        /// </summary>
        private static string lastTASCPhase = "";

        /// <summary>
        /// 一時保存用停車判定
        /// </summary>
        private static bool isStopped = false;

        /// <summary>
        /// イベント出力メソッド (運転開始, リセット, 終了)
        /// </summary>
        /// <param name="eventName">イベント名</param>
        public static void WriteEvent(string eventName)
        {
            if (isFailed) { return; }
            try
            {
                string[] values = new string[header.Length];
                for (int i = 0; i < values.Length; i++) { values[i] = ""; }
                values[0] = DateTime.Now.ToString("HH:mm:ss.fff");
                values[1] = eventName;
                WriteLine(string.Join(",", values));
            }
            catch
            {
                isFailed = true;
            }
        }

        /// <summary>
        /// 列車状態出力メソッド (定周期, TASC制動中, フェーズ変化時, 停車時)
        /// </summary>
        /// <param name="state">列車の状態</param>
        /// <param name="tasc">TASC演算クラス</param>
        public static void WriteState(TrainState state, TASCCalculator tasc)
        {
            if (isFailed) { return; }
            try
            {
                DateTime now = DateTime.Now;
                bool stopped = state.Speed.IsZero();
                string tascPhase = tasc.TASCPhase.ToText();
                string eventName = "";

                // イベント判定
                if (tascPhase != lastTASCPhase) { eventName = "TASCフェーズ変化"; }
                if (stopped && !isStopped) { eventName = (eventName.Length == 0) ? "停車" : $"{eventName}/停車"; }
                lastTASCPhase = tascPhase;
                isStopped = stopped;

                // イベントが無ければ、TASC制動中(停車中を除く)は毎周期、それ以外は定周期で出力
                if (eventName.Length == 0)
                {
                    if (!stopped && (tasc.TASCNotch < 0 || tasc.SAPPressure > 0.0f))
                    {
                        eventName = "制動中";
                    }
                    else
                    {
                        if ((now - lastWriteTime).TotalMilliseconds < intervalMs) { return; }
                        eventName = "定周期";
                    }
                }
                lastWriteTime = now;

                string[] values = new string[]
                {
                    now.ToString("HH:mm:ss.fff"),
                    eventName,
                    Escape(state.CarStates[0].CarModel),
                    state.CarStates.Count.ToString(),
                    Escape(state.nextStaName),
                    Escape(state.nextStopType),
                    Format(state.nextStaDistance),
                    Format(state.Speed),
                    Format(tasc.PatternSpeed),
                    Format(tasc.Deceleration),
                    Format(tasc.GradientAverage),
                    tascPhase,
                    tasc.TASCNotch.ToString(),
                    Format(tasc.SAPPressure),
                    // 保持段, 判定方式
                    tasc.GetTestLogText(),
                    Convert.ToString(state.Reverser, CultureInfo.InvariantCulture),
                };
                WriteLine(string.Join(",", values));
            }
            catch
            {
                isFailed = true;
            }
        }

        /// <summary>
        /// ログファイルを閉じる
        /// </summary>
        public static void Close()
        {
            try
            {
                if (writer != null)
                {
                    writer.Dispose();
                    writer = null;
                }
            }
            catch
            {
                isFailed = true;
            }
        }

        /// <summary>
        /// 1行出力メソッド (初回はファイルを作成し列名を出力)
        /// </summary>
        /// <param name="line">出力内容</param>
        private static void WriteLine(string line)
        {
            if (writer == null)
            {
                string logFilePath = Path.Combine(AppContext.BaseDirectory, $"TestLog_{DateTime.Now:yyyyMMdd_HHmmss}.csv");

                writer = new StreamWriter(logFilePath, false, new UTF8Encoding(true))
                {
                    AutoFlush = true
                };
                writer.WriteLine(string.Join(",", header));
            }
            writer.WriteLine(line);
        }

        /// <summary>
        /// 数値を小数第2位までの文字列に変換する
        /// </summary>
        /// <param name="value">変換する値</param>
        /// <returns>変換した文字列</returns>
        private static string Format(float value)
        {
            return value.ToString("F2", CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// 文字列をCSV出力用に変換する
        /// </summary>
        /// <param name="text">変換する文字列</param>
        /// <returns>変換した文字列</returns>
        private static string Escape(string text)
        {
            if (text == null) { return ""; }
            if (text.IndexOfAny(new char[] { ',', '"', '\r', '\n' }) < 0) { return text; }

            return $"\"{text.Replace("\"", "\"\"")}\"";
        }
    }
}
