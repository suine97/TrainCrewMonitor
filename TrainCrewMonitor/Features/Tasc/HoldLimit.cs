namespace TrainCrewMonitor.Features.Tasc
{
    /// <summary>
    /// 保持中の速度制限クラス
    /// </summary>
    public sealed class HoldLimit
    {
        /// <summary>
        /// 制限速度(km/h)
        /// </summary>
        public float Limit { get; set; }

        /// <summary>
        /// 制限速度までの残り距離(m)
        /// </summary>
        public float Distance { get; set; }
    }
}
