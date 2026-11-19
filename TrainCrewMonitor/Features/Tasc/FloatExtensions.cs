using System;

namespace TrainCrewMonitor.Features.Tasc
{
    /// <summary>
    /// float型拡張クラス
    /// </summary>
    public static class FloatExtensions
    {
        /// <summary>
        /// ゼロ判定用の既定閾値
        /// </summary>
        private const float ZeroThreshold = 0.0001f;

        /// <summary>
        /// ゼロ判定メソッド (既定閾値)
        /// </summary>
        /// <param name="self">判定する値</param>
        /// <returns>ゼロとみなせる場合はtrue</returns>
        public static bool IsZero(this float self)
        {
            return self.IsZero(ZeroThreshold);
        }

        /// <summary>
        /// ゼロ判定メソッド (閾値指定)
        /// </summary>
        /// <param name="self">判定する値</param>
        /// <param name="epsilon">ゼロとみなす閾値</param>
        /// <returns>ゼロとみなせる場合はtrue</returns>
        public static bool IsZero(this float self, float epsilon)
        {
            return Math.Abs(self) < epsilon;
        }
    }
}
