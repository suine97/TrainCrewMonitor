using TrainCrew;

namespace TrainCrewMonitor.Api
{
    /// <summary>
    /// 駅データ要求モード
    /// </summary>
    public enum StationRequestMode
    {
        /// <summary>
        /// 車両・駅データが確定するまで要求する
        /// </summary>
        UntilComplete,

        /// <summary>
        /// 毎周期要求する
        /// </summary>
        Always
    }

    /// <summary>
    /// TrainCrewClient設定クラス
    /// </summary>
    public sealed class TrainCrewClientOptions
    {
        /// <summary>
        /// ポーリング周期[ms]
        /// </summary>
        public int PollingInterval { get; set; } = 50;

        /// <summary>
        /// 要求する追加データ(信号・操作スイッチ)
        /// </summary>
        public DataRequest DataRequest { get; set; } = DataRequest.Signal | DataRequest.Switch;

        /// <summary>
        /// 駅データ要求モード
        /// </summary>
        public StationRequestMode StationRequestMode { get; set; } = StationRequestMode.UntilComplete;

        /// <summary>
        /// 車両・駅データを確定とみなす連続一致回数
        /// </summary>
        public int StableCount { get; set; } = 3;
    }
}
