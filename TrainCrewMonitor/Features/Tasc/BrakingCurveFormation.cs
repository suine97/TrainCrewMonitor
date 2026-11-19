using System.Collections.Generic;
using System.Text;
using TrainCrew;

namespace TrainCrewMonitor.Features.Tasc
{
    /// <summary>
    /// ブレーキ曲線の編成判定クラス
    /// (TrainState.CarStates から編成を判定し、binの編成のキーを作る)
    /// </summary>
    /// <remarks>
    /// ・運転台のある車両(HasDriverCab)で区切った1本を単位とする
    ///   (先頭の運転台から、次に運転台がある車両までを1単位とする)
    /// ・キーは「形式:両数」を '+' でつないだもの(例 "2:2+3:4" = 5300形2両+4300形4両)
    /// ・単位は (形式, 両数) の昇順に並べる(binを作る側と同じ規則。並び順は曲線に影響しない)
    /// </remarks>
    public static class BrakingCurveFormation
    {
        /// <summary>
        /// 編成のキー取得メソッド
        /// </summary>
        /// <param name="cars">先頭からの車両の状態</param>
        /// <returns>編成のキー (未対応の車両形式を含む場合などはnull)</returns>
        public static string GetKey(IReadOnlyList<CarState> cars)
        {
            if (cars == null || cars.Count == 0) { return null; }

            List<(int Model, int CarNum)> units = new List<(int Model, int CarNum)>();
            int start = 0;
            while (start < cars.Count)
            {
                // 次に運転台がある車両までを1単位とする (見つからなければ最後尾まで)
                int end = start + 1;
                while (end < cars.Count && !cars[end].HasDriverCab) { end++; }
                if (end >= cars.Count) { end = cars.Count - 1; }

                // 未対応の車両形式は判定不能 (5320形扱いにはしない)
                TrainSpec spec = TrainSpec.Find(cars[start].CarModel);
                if (spec.CarModelName != cars[start].CarModel) { return null; }

                units.Add(((int)spec.Model, end - start + 1));
                start = end + 1;
            }
            units.Sort();

            StringBuilder sb = new StringBuilder();
            foreach ((int model, int carNum) in units)
            {
                if (sb.Length > 0) { sb.Append('+'); }
                sb.Append(model).Append(':').Append(carNum);
            }
            return sb.ToString();
        }
    }
}
