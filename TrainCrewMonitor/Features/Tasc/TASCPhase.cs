namespace TrainCrewMonitor.Features.Tasc
{
    /// <summary>
    /// TASC 動作フェーズ
    /// </summary>
    public enum TASCPhase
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
        /// 停車制御
        /// </summary>
        StopControl,

        /// <summary>
        /// 停車制御(低減)
        /// </summary>
        StopControlReduction,

        /// <summary>
        /// 速度制御
        /// </summary>
        SpeedControl,

        /// <summary>
        /// 抑速制御
        /// </summary>
        HoldingControl,

        /// <summary>
        /// 停車
        /// </summary>
        Stopped,
    }
}
