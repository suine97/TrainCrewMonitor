using System;
using System.Collections.Generic;
using System.Linq;

namespace TrainCrewMonitor.Features.Tasc
{
    /// <summary>
    /// データクラス
    /// </summary>
    public static class CalcUtility
    {
        /// <summary>
        /// リストから指定した値に一番近い値を持つインデックスを取得する
        /// </summary>
        /// <param name="list">検索対象のリスト</param>
        /// <param name="value">検索する値</param>
        /// <returns>一番近い値を持つインデックス</returns>
        public static int FindClosestIndex(List<float> list, float value)
        {
            float closest = list.Aggregate((x, y) => Math.Abs(x - value) < Math.Abs(y - value) ? x : y);
            return list.IndexOf(closest);
        }

        /// <summary>
        /// 偶数かどうかを判定する
        /// </summary>
        /// <param name="num">判定する整数</param>
        /// <returns>偶数ならtrue</returns>
        public static bool IsEven(int num)
        {
            return (num % 2 == 0);
        }
    }
}
