using System.Linq;

namespace TrainCrewMonitor.Features.Tasc
{
    /// <summary>
    /// 車両性能クラス
    /// (車両形式を追加する場合は、TrainModelと車両性能一覧に追加する)
    /// </summary>
    public sealed class TrainSpec
    {
        /// <summary>
        /// 車両形式
        /// </summary>
        public TrainModel Model { get; private set; }

        /// <summary>
        /// 車両形式名 (TrainCrewから取得される文字列)
        /// </summary>
        public string CarModelName { get; private set; }

        /// <summary>
        /// ツーハンドル運転台判定
        /// </summary>
        public bool IsTwoHandle { get; private set; }

        /// <summary>
        /// 電磁直通ブレーキ車判定
        /// </summary>
        public bool IsSMEEBrake { get; private set; }

        /// <summary>
        /// 空走時間[s]
        /// </summary>
        public float FreeRunningTime { get; private set; }

        /// <summary>
        /// ブレーキ曲線用の空走時間[s]
        /// (ブレーキ指令から所定の減速度に達するまでの時間。ブレーキパターンの実測値。
        ///  ブレーキ曲線・段数別減速度による停車制御・速度制御の判定に使用する)
        /// </summary>
        public float BrakingCurveFreeRunningTime { get; private set; }

        /// <summary>
        /// 最大減速度[km/h/s]
        /// </summary>
        public float MaxDeceleration { get; private set; }

        /// <summary>
        /// 最大SAP圧力値[kPa]
        /// </summary>
        public float MaxPressure { get; private set; }

        /// <summary>
        /// 減速度係数(%)
        /// </summary>
        public float[] ConstDeceleration { get; private set; }

        /// <summary>
        /// 1段あたりのSAP圧力値[kPa] (電磁直通ブレーキ車用)
        /// (TrainCrewのSAP圧力値は 段数×50kPa のため、最大SAP圧力値を常用最大段数で割った値とする。末尾は非常ブレーキ)
        /// </summary>
        public float SAPPressurePerNotch
        {
            get { return MaxPressure / (ConstDeceleration.Length - 2); }
        }

        /// <summary>
        /// 減速度係数(%) ワンハンドル車
        /// </summary>
        private static readonly float[] constDecelerationOneHandle = new float[] { 0.00f, 0.00f, 0.18f, 0.33f, 0.49f, 0.61f, 0.75f, 0.89f, 1.00f };

        /// <summary>
        /// 減速度係数(%) ツーハンドル車
        /// </summary>
        private static readonly float[] constDecelerationTwoHandle = new float[] { 0.00f, 0.11f, 0.23f, 0.36f, 0.50f, 0.64f, 0.77f, 0.91f, 1.00f };

        /// <summary>
        /// 減速度係数(%) 電磁直通ブレーキ車
        /// </summary>
        private static readonly float[] constDecelerationSMEE = new float[] { 0.00f, 0.11f, 0.22f, 0.33f, 0.45f, 0.56f, 0.67f, 0.78f, 0.89f, 1.00f };

        /// <summary>
        /// 車両性能一覧
        /// </summary>
        private static readonly TrainSpec[] specList = new TrainSpec[]
        {
            //                 車両形式                       形式名   ツーハンドル 電磁直通 空走時間 最大減速度 最大SAP圧  減速度係数                 曲線用空走時間
            new TrainSpec(TrainModel.None,        "",      false, false, 2.0f, 4.60f, 400.00f, constDecelerationOneHandle, 1.37f),
            new TrainSpec(TrainModel.Series5320,  "5320",  false, false, 2.0f, 4.60f, 400.00f, constDecelerationOneHandle, 1.37f),
            new TrainSpec(TrainModel.Series5300,  "5300",  false, false, 2.0f, 4.60f, 400.00f, constDecelerationOneHandle, 1.38f),
            new TrainSpec(TrainModel.Series4300,  "4300",  false, false, 2.0f, 4.60f, 400.00f, constDecelerationOneHandle, 1.35f),
            new TrainSpec(TrainModel.Car4321F,    "4321",  false, false, 2.0f, 4.60f, 400.00f, constDecelerationOneHandle, 1.37f),
            new TrainSpec(TrainModel.Series4000,  "4000",  true,  false, 2.0f, 4.20f, 400.00f, constDecelerationTwoHandle, 1.68f),
            new TrainSpec(TrainModel.Car4000R,    "4000R", true,  false, 2.0f, 4.20f, 400.00f, constDecelerationTwoHandle, 1.43f),
            new TrainSpec(TrainModel.Series50000, "50000", false, false, 2.0f, 4.60f, 400.00f, constDecelerationOneHandle, 2.02f),
            new TrainSpec(TrainModel.Car3300V,    "3300V", false, false, 2.0f, 4.60f, 400.00f, constDecelerationOneHandle, 1.56f),
            new TrainSpec(TrainModel.Series3000,  "3000",  true,  true,  2.0f, 3.80f, 400.00f, constDecelerationSMEE,      3.89f),
            new TrainSpec(TrainModel.Series3020,  "3020",  true,  true,  2.0f, 3.80f, 400.00f, constDecelerationSMEE,      3.23f),
            new TrainSpec(TrainModel.Series4600,  "4600",  false, false, 2.0f, 4.60f, 400.00f, constDecelerationOneHandle, 1.53f),
            new TrainSpec(TrainModel.Series5600,  "5600",  false, false, 2.0f, 4.60f, 400.00f, constDecelerationOneHandle, 1.38f),
        };

        /// <summary>
        /// コンストラクタ
        /// </summary>
        private TrainSpec(TrainModel model, string carModelName, bool isTwoHandle, bool isSMEEBrake, float freeRunningTime, float maxDeceleration, float maxPressure, float[] constDeceleration, float brakingCurveFreeRunningTime)
        {
            Model = model;
            CarModelName = carModelName;
            IsTwoHandle = isTwoHandle;
            IsSMEEBrake = isSMEEBrake;
            FreeRunningTime = freeRunningTime;
            MaxDeceleration = maxDeceleration;
            MaxPressure = maxPressure;
            ConstDeceleration = constDeceleration;
            BrakingCurveFreeRunningTime = brakingCurveFreeRunningTime;
        }

        /// <summary>
        /// 車両形式から車両性能を取得する
        /// </summary>
        /// <param name="model">車両形式</param>
        /// <returns>車両性能</returns>
        public static TrainSpec Find(TrainModel model)
        {
            return specList.First(s => s.Model == model);
        }

        /// <summary>
        /// 車両形式名から車両性能を取得する (未対応の車両形式は5320形として扱う)
        /// </summary>
        /// <param name="carModelName">車両形式名</param>
        /// <returns>車両性能</returns>
        public static TrainSpec Find(string carModelName)
        {
            TrainSpec spec = specList.FirstOrDefault(s => s.Model != TrainModel.None && s.CarModelName == carModelName);

            return spec ?? Find(TrainModel.Series5320);
        }
    }
}
