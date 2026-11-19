namespace TrainCrewMonitor.Features.Tasc
{
    /// <summary>
    /// ブレーキ段数別減速度情報クラス
    /// (ブレーキ段数・抑速段数の速度ごとの減速度)
    /// </summary>
    public sealed class DecelerationData
    {
        /// <summary>
        /// 車両形式名 (TrainCrewから取得される文字列)
        /// </summary>
        public string CarModel { get; set; }

        /// <summary>
        /// 編成両数
        /// </summary>
        public int CarNum { get; set; }

        /// <summary>
        /// 段数 (ブレーキ段数は TrainSpec.ConstDeceleration の添字、抑速1〜3は-1〜-3)
        /// </summary>
        public int Notch { get; set; }

        /// <summary>
        /// 速度(km/h)
        /// </summary>
        public float Speed { get; set; }

        /// <summary>
        /// 減速度(km/h/s)
        /// </summary>
        public float Deceleration { get; set; }
    }
}
