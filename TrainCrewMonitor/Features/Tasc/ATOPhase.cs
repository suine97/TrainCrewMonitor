namespace TrainCrewMonitor.Features.Tasc
{
    /// <summary>
    /// ATO 動作フェーズ
    /// </summary>
    public enum ATOPhase
    {
        /// <summary>
        /// 解除
        /// </summary>
        Release,

        /// <summary>
        /// 制御待機
        /// </summary>
        Standby,

        /// <summary>
        /// 加速制御
        /// </summary>
        Acceleration,

        /// <summary>
        /// 駅停車
        /// </summary>
        StationStop,

        /// <summary>
        /// 機外停車
        /// </summary>
        OutsideStop,

        /// <summary>
        /// 応答待機
        /// </summary>
        ResponseWait,
    }
}
