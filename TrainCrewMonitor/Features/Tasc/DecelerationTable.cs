using System;
using System.Collections.Generic;
using System.Linq;

namespace TrainCrewMonitor.Features.Tasc
{
    /// <summary>
    /// ブレーキ段数別減速度テーブルクラス
    /// (車両形式・編成両数・段数ごとに、速度に対する減速度を引く)
    /// </summary>
    /// <remarks>
    /// 減速度は平坦線の値(走行抵抗を含む)とし、
    /// 勾配による加速度は呼び出し側で与える。
    /// 該当する編成両数が無い場合は最も近い編成両数のデータを使う。
    /// </remarks>
    public sealed class DecelerationTable
    {
        /// <summary>
        /// 減速度演算の時間刻み[s]
        /// </summary>
        private const float DistanceStepTime = 0.5f;

        /// <summary>
        /// 減速できない場合の距離[m]
        /// </summary>
        public const float UnreachableDistance = 1000.0f;

        /// <summary>
        /// 減速できるとみなす最小の減速度[km/h/s]
        /// (勾配による加速度との差がこれ未満の場合は減速できないとみなす。
        ///  差が0に近いと速度がほとんど変化せず、演算が終わらなくなるため)
        /// </summary>
        private const float MinimumDeceleration = 0.05f;

        /// <summary>
        /// 減速距離演算の最大繰り返し回数 (これを超えた場合は減速できないとみなす)
        /// </summary>
        private const int MaxDistanceSteps = 10000;

        /// <summary>
        /// 車両形式 → 編成両数 → 段数 → 速度・減速度 (速度の昇順)
        /// </summary>
        private readonly Dictionary<string, Dictionary<int, Dictionary<int, (float[] Speeds, float[] Decelerations)>>> table
            = new Dictionary<string, Dictionary<int, Dictionary<int, (float[] Speeds, float[] Decelerations)>>>();

        /// <summary>
        /// コンストラクタ
        /// </summary>
        /// <param name="list">減速度情報</param>
        public DecelerationTable(IEnumerable<DecelerationData> list)
        {
            foreach (var group in list.GroupBy(s => (s.CarModel, s.CarNum, s.Notch)))
            {
                var points = group.OrderBy(s => s.Speed).ToArray();

                if (!table.TryGetValue(group.Key.CarModel, out var byCarNum))
                {
                    table[group.Key.CarModel] = byCarNum = new Dictionary<int, Dictionary<int, (float[], float[])>>();
                }
                if (!byCarNum.TryGetValue(group.Key.CarNum, out var byNotch))
                {
                    byCarNum[group.Key.CarNum] = byNotch = new Dictionary<int, (float[], float[])>();
                }
                byNotch[group.Key.Notch] = (points.Select(s => s.Speed).ToArray(), points.Select(s => s.Deceleration).ToArray());
            }
        }

        /// <summary>
        /// 段数の有無判定メソッド
        /// </summary>
        /// <param name="carModel">車両形式名</param>
        /// <param name="carCount">編成両数</param>
        /// <param name="notch">段数</param>
        /// <returns>減速度情報があればtrue</returns>
        public bool HasNotch(string carModel, int carCount, int notch)
        {
            return TryGetPoints(carModel, carCount, notch, out _, out _);
        }

        /// <summary>
        /// 減速度取得メソッド
        /// </summary>
        /// <param name="carModel">車両形式名</param>
        /// <param name="carCount">編成両数</param>
        /// <param name="notch">段数</param>
        /// <param name="speed">速度[km/h]</param>
        /// <param name="deceleration">減速度[km/h/s] (速度の範囲外は端の値)</param>
        /// <returns>取得できればtrue (車両形式・段数の情報が無ければfalse)</returns>
        public bool TryGetDeceleration(string carModel, int carCount, int notch, float speed, out float deceleration)
        {
            deceleration = 0.0f;
            if (!TryGetPoints(carModel, carCount, notch, out float[] speeds, out float[] decelerations)) { return false; }

            deceleration = Interpolate(speeds, decelerations, speed);
            return true;
        }

        /// <summary>
        /// 減速距離取得メソッド (時間刻みで積分する)
        /// </summary>
        /// <param name="carModel">車両形式名</param>
        /// <param name="carCount">編成両数</param>
        /// <param name="notch">段数</param>
        /// <param name="speed">現在速度[km/h]</param>
        /// <param name="targetSpeed">目標速度[km/h]</param>
        /// <param name="pitchAcceleration">勾配による加速度[km/h/s] (下り勾配が正)</param>
        /// <param name="distance">目標速度まで減速する距離[m] (減速できない場合は UnreachableDistance)</param>
        /// <returns>取得できればtrue (車両形式・段数の情報が無ければfalse)</returns>
        public bool TryGetDistance(string carModel, int carCount, int notch, float speed, float targetSpeed, float pitchAcceleration, out float distance)
        {
            distance = 0.0f;
            if (!TryGetPoints(carModel, carCount, notch, out float[] speeds, out float[] decelerations)) { return false; }
            if (speed <= targetSpeed) { return true; }

            float nowSpeed = speed;
            int stepCount = 0;
            while (nowSpeed > targetSpeed)
            {
                // 減速度が勾配による加速度をほとんど上回らない、または距離・繰り返し回数が上限を超えたら減速できないとみなす
                float deceleration = Interpolate(speeds, decelerations, nowSpeed) - pitchAcceleration;
                if (deceleration < MinimumDeceleration || distance > UnreachableDistance || ++stepCount > MaxDistanceSteps)
                {
                    distance = UnreachableDistance;
                    return true;
                }

                float nextSpeed = nowSpeed - deceleration * DistanceStepTime;
                if (nextSpeed < targetSpeed)
                {
                    float rate = (nowSpeed - targetSpeed) / (nowSpeed - nextSpeed);
                    distance += (nowSpeed + targetSpeed) * 0.5f / 3.6f * DistanceStepTime * rate;
                    break;
                }

                distance += (nowSpeed + nextSpeed) * 0.5f / 3.6f * DistanceStepTime;
                nowSpeed = nextSpeed;
            }
            return true;
        }

        /// <summary>
        /// 速度・減速度の配列取得メソッド (編成両数が最も近いデータを使用)
        /// </summary>
        private bool TryGetPoints(string carModel, int carCount, int notch, out float[] speeds, out float[] decelerations)
        {
            speeds = null;
            decelerations = null;
            if (carModel == null || !table.TryGetValue(carModel, out var byCarNum)) { return false; }

            var candidates = byCarNum.Where(c => c.Value.ContainsKey(notch)).ToList();
            if (candidates.Count == 0) { return false; }

            var nearest = candidates.OrderBy(c => Math.Abs(c.Key - carCount)).ThenBy(c => c.Key).First();
            (speeds, decelerations) = nearest.Value[notch];
            return speeds.Length > 0;
        }

        /// <summary>
        /// 速度に対する減速度の線形補間メソッド (速度の範囲外は端の値)
        /// </summary>
        private static float Interpolate(float[] speeds, float[] decelerations, float speed)
        {
            if (speed <= speeds[0]) { return decelerations[0]; }
            for (int i = 0; i < speeds.Length - 1; i++)
            {
                if (speed <= speeds[i + 1])
                {
                    float rate = (speed - speeds[i]) / (speeds[i + 1] - speeds[i]);
                    return decelerations[i] + (decelerations[i + 1] - decelerations[i]) * rate;
                }
            }
            return decelerations[decelerations.Length - 1];
        }
    }
}
