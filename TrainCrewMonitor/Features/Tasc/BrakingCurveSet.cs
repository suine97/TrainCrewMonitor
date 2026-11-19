using System;
using System.Collections.Generic;
using System.IO;

namespace TrainCrewMonitor.Features.Tasc
{
    /// <summary>
    /// ブレーキ曲線データクラス
    /// </summary>
    /// <remarks>
    /// Bin\(駅名).bin から読み込んだ、勾配地形情報を織り込み済みのブレーキ曲線。
    /// (TrainCrewBrakePatternBuilder で生成し、TrainCrewBrakingViewer と同じ形式を読む)
    /// ファイルの構造は MessagePack で以下の通り(バージョン2)。
    ///   ルート    array: [バージョン(=2), レイアウト, 距離の刻み幅[m], 速度の上限[km/h], 曲線]
    ///   曲線      map  : キーは方向(0=下り, 1=上り)
    ///   第2階層   map  : レイアウト2 … キーは編成(string、BrakingCurveFormation 参照)
    ///                    レイアウト0 … キーは車両形式(TrainModel の値)
    ///   第3階層   map  : キーはブレーキノッチ(TrainSpec.ConstDeceleration の添字と同じ値)
    ///   第4階層   array: 速度[km/h](停止位置から手前へ、刻み幅ごと)
    /// 距離は 添字×刻み幅 で求まる。速度の上限に達した曲線はその点で打ち切られているので、
    /// 配列の末尾より手前の距離は末尾の値(=上限)で頭打ちにする。
    /// ブレーキが効かないノッチは曲線そのものが入っていない。
    /// 曲線は空走時間を含まない(停止位置から手前へ積分したブレーキ曲線そのもの)。
    ///
    /// レイアウト2で同じ編成が無い場合は、先頭車の形式の単独編成のうち
    /// 両数が最も近いもの(同じ近さなら少ない方)を代わりに使う。
    /// </remarks>
    public sealed class BrakingCurveSet
    {
        /// <summary>
        /// 対応するファイルのバージョン
        /// </summary>
        private const int FileVersion = 2;

        /// <summary>
        /// レイアウト (方向→車両形式→ノッチ)
        /// </summary>
        private const int LayoutByModel = 0;

        /// <summary>
        /// レイアウト (方向→編成→ノッチ)
        /// </summary>
        private const int LayoutByFormation = 2;

        /// <summary>
        /// 読み込み条件
        /// </summary>
        public BrakingCurveRequest Request { get; }

        /// <summary>
        /// 実際に使った編成 (代わりの編成を使ったときは Request.FormationKey と異なる。レイアウト0はnull)
        /// </summary>
        public string UsedFormationKey { get; }

        /// <summary>
        /// ノッチ別の速度[km/h] (距離の昇順、該当データが無いノッチはnull)
        /// (ノッチごとに長さが異なる。速度の上限に達した点で打ち切られている)
        /// </summary>
        private readonly float[][] speeds;

        /// <summary>
        /// 距離の刻み幅[m]
        /// </summary>
        private readonly float step;

        /// <summary>
        /// コンストラクタ
        /// </summary>
        private BrakingCurveSet(BrakingCurveRequest request, string usedFormationKey, float[][] speeds, float step)
        {
            Request = request;
            UsedFormationKey = usedFormationKey;
            this.speeds = speeds;
            this.step = step;
        }

        /// <summary>
        /// 速度取得メソッド
        /// </summary>
        /// <param name="notch">ブレーキノッチ (TrainSpec.ConstDeceleration の添字)</param>
        /// <param name="distance">停止位置までの距離[m]</param>
        /// <param name="speed">その地点の速度[km/h]</param>
        /// <returns>該当するデータがあればtrue</returns>
        public bool TryGetSpeed(int notch, float distance, out float speed)
        {
            speed = 0.0f;
            if (notch < 0 || notch >= speeds.Length) { return false; }

            float[] values = speeds[notch];
            if (values == null || values.Length == 0) { return false; }

            // データの範囲外の距離は端の値で頭打ちにする (曲線の長さはノッチごとに異なる)
            float position = distance / step;
            int index;
            if (!(position > 0.0f)) { index = 0; }
            else if (position >= values.Length - 1) { index = values.Length - 1; }
            else { index = (int)MathF.Round(position); }

            speed = values[index];
            return true;
        }

        /// <summary>
        /// 等価ノッチ演算メソッド
        /// (現在速度が隣り合うノッチの曲線のどの位置にあるかを補間し、ノッチと減速度係数に換算する)
        /// </summary>
        /// <param name="nowSpeed">現在速度[km/h]</param>
        /// <param name="distance">停止位置までの距離[m]</param>
        /// <param name="constDeceleration">減速度係数 (TrainSpec.ConstDeceleration)</param>
        /// <param name="index">最も近いノッチ (TrainSpec.ConstDeceleration の添字)</param>
        /// <param name="coefficient">等価減速度係数 (最大減速度に対する比)</param>
        /// <returns>演算できればtrue (曲線が無ければfalse)</returns>
        /// <remarks>
        /// 同じ距離で比べると、曲線の速度の2乗は減速度に比例する。
        /// そのため速度の2乗で補間し、補間位置を減速度係数の補間に使う。
        /// (従来の「演算減速度に最も近い段数」と同じ考え方で、0.5を境に最も近いノッチを選ぶ)
        /// </remarks>
        public bool TryGetEquivalentNotch(float nowSpeed, float distance, float[] constDeceleration, out int index, out float coefficient)
        {
            index = 0;
            coefficient = 0.0f;

            // 曲線のあるノッチを弱い順に取得
            // (速度の上限で打ち切られた先は「上限以上」の意味しか持たないため比較に使わない)
            List<int> notches = new List<int>();
            List<float> squares = new List<float>();
            for (int i = 0; i < constDeceleration.Length; i++)
            {
                if (constDeceleration[i] <= 0.0f) { continue; }
                if (IsBeyondCurve(i, distance)) { continue; }
                if (!TryGetSpeed(i, distance, out float s) || s <= 0.0f) { continue; }

                notches.Add(i);
                squares.Add(s * s);
            }
            if (notches.Count == 0) { return false; }

            float v2 = nowSpeed * nowSpeed;

            // 最も弱いノッチの曲線以下なら、そのノッチの曲線との比で換算
            if (v2 <= squares[0])
            {
                index = notches[0];
                coefficient = constDeceleration[index] * (v2 / squares[0]);
                return true;
            }

            // 隣り合うノッチの曲線の間を補間
            for (int i = 1; i < notches.Count; i++)
            {
                // 速度が増えていない区間(データの不整合)は比較に使わない
                if (squares[i] <= squares[i - 1]) { continue; }
                if (v2 > squares[i]) { continue; }

                float rate = (v2 - squares[i - 1]) / (squares[i] - squares[i - 1]);
                int weak = notches[i - 1];
                int strong = notches[i];
                index = (rate < 0.5f) ? weak : strong;
                coefficient = constDeceleration[weak] + (constDeceleration[strong] - constDeceleration[weak]) * rate;
                return true;
            }

            // 最も強いノッチの曲線を越えている場合は、そのノッチの曲線との比で換算
            int last = notches.Count - 1;
            index = notches[last];
            coefficient = constDeceleration[index] * (v2 / squares[last]);
            return true;
        }

        /// <summary>
        /// 曲線の有無判定メソッド
        /// </summary>
        /// <param name="notch">ブレーキノッチ (TrainSpec.ConstDeceleration の添字)</param>
        /// <returns>曲線があればtrue</returns>
        public bool HasCurve(int notch)
        {
            return notch >= 0 && notch < speeds.Length && speeds[notch] != null && speeds[notch].Length > 0;
        }

        /// <summary>
        /// 曲線のあるノッチ検索メソッド
        /// </summary>
        /// <param name="notch">検索の起点となるノッチ (起点自身は含まない)</param>
        /// <param name="direction">検索方向 (1=強い側, -1=弱い側)</param>
        /// <param name="maxNotch">検索する最大のノッチ</param>
        /// <param name="constDeceleration">減速度係数 (TrainSpec.ConstDeceleration、係数0のノッチは対象外)</param>
        /// <returns>見つかったノッチ (無ければ-1)</returns>
        public int FindNotch(int notch, int direction, int maxNotch, float[] constDeceleration)
        {
            for (int i = notch + direction; i >= 1 && i <= maxNotch && i < constDeceleration.Length; i += direction)
            {
                if (constDeceleration[i] > 0.0f && HasCurve(i)) { return i; }
            }
            return -1;
        }

        /// <summary>
        /// 停止距離取得メソッド
        /// </summary>
        /// <param name="notch">ブレーキノッチ (TrainSpec.ConstDeceleration の添字)</param>
        /// <param name="speed">速度[km/h]</param>
        /// <param name="distance">指定ノッチで速度から停止位置に停止できる距離[m]</param>
        /// <returns>取得できればtrue (曲線が無い、または速度が曲線の上限を越える場合はfalse)</returns>
        public bool TryGetStoppingDistance(int notch, float speed, out float distance)
        {
            distance = 0.0f;
            if (!HasCurve(notch)) { return false; }

            float[] values = speeds[notch];
            if (speed > values[values.Length - 1]) { return false; }

            // 速度が指定速度以上となる最初の添字を二分探索 (曲線は距離の昇順に速度が増加する)
            int low = 0;
            int high = values.Length - 1;
            while (low < high)
            {
                int mid = (low + high) / 2;
                if (values[mid] < speed) { low = mid + 1; }
                else { high = mid; }
            }

            distance = low * step;
            return true;
        }

        /// <summary>
        /// 曲線の範囲外判定メソッド
        /// </summary>
        /// <param name="notch">ブレーキノッチ (TrainSpec.ConstDeceleration の添字)</param>
        /// <param name="distance">停止位置までの距離[m]</param>
        /// <returns>曲線の末尾より手前(速度の上限で打ち切られた先)ならtrue</returns>
        private bool IsBeyondCurve(int notch, float distance)
        {
            if (notch < 0 || notch >= speeds.Length || speeds[notch] == null) { return false; }

            return distance / step > speeds[notch].Length - 1;
        }

        /// <summary>
        /// 読み込みメソッド
        /// </summary>
        /// <param name="filePath">ファイルパス</param>
        /// <param name="request">読み込む条件</param>
        /// <returns>読み込んだ曲線 (該当データが無ければnull)</returns>
        /// <remarks>
        /// ファイルは40MB前後あるが、必要なのは1方向×1編成の分だけなので、
        /// 該当しない方向・編成はデコードせず読み飛ばす。
        /// </remarks>
        public static BrakingCurveSet Load(string filePath, BrakingCurveRequest request)
        {
            MessagePackReader reader = new MessagePackReader(File.ReadAllBytes(filePath));

            // ヘッダ読み込み (ルートが array のバージョン2のみ対応)
            if (!reader.IsNextArray()) { throw new FormatException("未対応の形式です (バージョン2より前の形式)"); }

            int headerCount = reader.ReadArrayHeader();
            if (headerCount < 5) { throw new FormatException("ヘッダの要素数が足りません"); }

            int version = reader.ReadInt();
            if (version != FileVersion) { throw new FormatException($"未対応のバージョンです ({version})"); }

            int layout = reader.ReadInt();
            if (layout != LayoutByModel && layout != LayoutByFormation) { throw new FormatException($"未対応のレイアウトです ({layout})"); }

            float step = reader.ReadSingle();
            reader.Skip();  // 速度の上限 (曲線の末尾の値として織り込み済み)
            if (!(step > 0.0f)) { throw new FormatException("距離の刻み幅が不正です"); }

            int directionCount = reader.ReadMapHeader();
            for (int d = 0; d < directionCount; d++)
            {
                if (reader.ReadInt() != request.DirectionKey)
                {
                    reader.Skip();
                    continue;
                }

                if (layout == LayoutByFormation) { return FindFormation(reader, request, step); }

                int modelCount = reader.ReadMapHeader();
                for (int m = 0; m < modelCount; m++)
                {
                    if (reader.ReadInt() != (int)request.Model)
                    {
                        reader.Skip();
                        continue;
                    }
                    return ReadNotches(reader, request, null, step);
                }
                return null;
            }
            return null;
        }

        /// <summary>
        /// 編成の検索メソッド (レイアウト2)
        /// </summary>
        /// <remarks>
        /// 同じ編成があればそれを読む。無ければ先頭車の形式の単独編成のうち、
        /// 両数が最も近いもの(同じ近さなら少ない方)を読む。
        /// </remarks>
        private static BrakingCurveSet FindFormation(MessagePackReader reader, BrakingCurveRequest request, float step)
        {
            string singlePrefix = $"{(int)request.Model}:";
            string nearKey = null;
            int nearCarNum = 0;
            int nearPosition = -1;

            int formationCount = reader.ReadMapHeader();
            for (int f = 0; f < formationCount; f++)
            {
                string key = reader.ReadString();

                if (request.FormationKey != null && string.Equals(key, request.FormationKey, StringComparison.Ordinal))
                {
                    return ReadNotches(reader, request, key, step);
                }

                // 先頭車の形式の単独編成なら代わりの候補として位置を覚えておく
                if (key != null && key.StartsWith(singlePrefix, StringComparison.Ordinal) && key.IndexOf('+') < 0
                    && int.TryParse(key.Substring(singlePrefix.Length), out int carNum))
                {
                    int diff = Math.Abs(carNum - request.CarCount);
                    int nearDiff = Math.Abs(nearCarNum - request.CarCount);
                    if (nearKey == null || diff < nearDiff || (diff == nearDiff && carNum < nearCarNum))
                    {
                        nearKey = key;
                        nearCarNum = carNum;
                        nearPosition = reader.Position;
                    }
                }

                reader.Skip();
            }

            if (nearKey == null) { return null; }

            reader.Position = nearPosition;
            return ReadNotches(reader, request, nearKey, step);
        }

        /// <summary>
        /// ノッチ別曲線の読み込みメソッド
        /// </summary>
        private static BrakingCurveSet ReadNotches(MessagePackReader reader, BrakingCurveRequest request, string usedFormationKey, float step)
        {
            Dictionary<int, float[]> curves = new Dictionary<int, float[]>();
            int maxNotch = -1;

            int notchCount = reader.ReadMapHeader();
            for (int n = 0; n < notchCount; n++)
            {
                int notch = reader.ReadInt();
                int pointCount = reader.ReadArrayHeader();

                float[] values = new float[pointCount];
                for (int i = 0; i < pointCount; i++)
                {
                    values[i] = reader.ReadSingle();
                }

                if (pointCount < 2 || notch < 0) { continue; }

                curves[notch] = values;
                maxNotch = Math.Max(maxNotch, notch);
            }

            if (curves.Count == 0) { return null; }

            float[][] speeds = new float[maxNotch + 1][];
            foreach (KeyValuePair<int, float[]> curve in curves)
            {
                speeds[curve.Key] = curve.Value;
            }
            return new BrakingCurveSet(request, usedFormationKey, speeds, step);
        }
    }
}
