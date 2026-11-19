using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using TrainCrewMonitor.Common;

namespace TrainCrewMonitor.Features.Tasc
{
    /// <summary>
    /// ブレーキ曲線データ管理クラス
    /// </summary>
    /// <remarks>
    /// 駅・方向・車両形式・編成が変わったときだけ、バックグラウンドで読み込む。
    /// ファイルが40MB前後あるためTASC演算のスレッドでは読み込まない。
    /// </remarks>
    public sealed class BrakingCurveRepository
    {
        /// <summary>
        /// ブレーキ曲線データの格納フォルダ (実行ファイルのフォルダからの相対パス)
        /// </summary>
        private readonly string directoryName;

        private readonly object lockObject = new object();

        /// <summary>
        /// 読み込みを試みた条件 (成否に関わらず記録し、同じ条件で読み直さない)
        /// </summary>
        private BrakingCurveRequest attempted;

        /// <summary>
        /// 読み込み済みの曲線
        /// </summary>
        private BrakingCurveSet current;

        /// <summary>
        /// 読み込み状況
        /// </summary>
        private string status = "bin未要求";

        /// <summary>
        /// 読み込み状況 (binが使われない原因の切り分け用)
        /// </summary>
        public string Status
        {
            get { return Volatile.Read(ref status); }
        }

        /// <summary>
        /// コンストラクタ
        /// </summary>
        /// <param name="directoryName">ブレーキ曲線データの格納フォルダ (電制ありは Bin、空気ブレーキのみは Bin_Air)</param>
        public BrakingCurveRepository(string directoryName = "Bin")
        {
            this.directoryName = directoryName;
        }

        /// <summary>
        /// 指定した条件の曲線取得メソッド
        /// </summary>
        /// <param name="request">読み込み条件</param>
        /// <returns>読み込み済みの曲線 (条件が一致しない、または読み込み中・失敗時はnull)</returns>
        public BrakingCurveSet Get(BrakingCurveRequest request)
        {
            BrakingCurveSet set = Volatile.Read(ref current);
            return (set != null && set.Request.IsSame(request)) ? set : null;
        }

        /// <summary>
        /// 曲線の読み込み要求メソッド
        /// </summary>
        /// <param name="request">読み込み条件</param>
        public void Request(BrakingCurveRequest request)
        {
            if (request == null || string.IsNullOrEmpty(request.StationName)) { return; }

            lock (lockObject)
            {
                if (request.IsSame(attempted)) { return; }
                attempted = request;
            }

            SetStatus($"{directoryName}読込中: {request}");

            Task.Run(() =>
            {
                try
                {
                    string path = ResolveFilePath(request.StationName);
                    if (path == null)
                    {
                        SetStatus($"{directoryName}無し: {Path.Combine(directoryName, request.StationName + ".bin")}");
                        return;
                    }

                    BrakingCurveSet set = BrakingCurveSet.Load(path, request);
                    if (set == null)
                    {
                        SetStatus($"{directoryName}該当データ無し: {request}");
                        return;
                    }

                    Volatile.Write(ref current, set);
                    SetStatus($"{directoryName}読込済: {request} (使用編成 {set.UsedFormationKey ?? "車両形式別"})");
                }
                catch (Exception ex)
                {
                    SetStatus($"{directoryName}読込失敗: {request}");
                    Logger.Error($"binファイル読み込みエラー ({directoryName} {request})", ex);
                }
            });
        }

        /// <summary>
        /// ブレーキ曲線データのファイルパス解決メソッド
        /// </summary>
        /// <param name="stationName">駅名</param>
        /// <returns>存在するファイルのパス (見つからなければnull)</returns>
        private string ResolveFilePath(string stationName)
        {
            // 実行ファイルのフォルダを基準に検索
            string path = Path.Combine(AppContext.BaseDirectory, directoryName, stationName + ".bin");
            return File.Exists(path) ? path : null;
        }

        /// <summary>
        /// 読み込み状況設定メソッド (ログにも出力する)
        /// </summary>
        /// <param name="text">読み込み状況</param>
        private void SetStatus(string text)
        {
            Volatile.Write(ref status, text);
            Logger.Info(text);
        }
    }
}
