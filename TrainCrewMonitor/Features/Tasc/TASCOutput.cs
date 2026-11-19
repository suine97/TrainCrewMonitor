namespace TrainCrewMonitor.Features.Tasc
{
    /// <summary>
    /// TASC/ATO 出力値クラス (TrainCrewへ出力する値)
    /// </summary>
    public sealed class TASCOutput
    {
        /// <summary>
        /// ATOノッチ出力値 (出力しない場合はnull)
        /// </summary>
        public int? Notch { get; set; }

        /// <summary>
        /// SAP圧力出力値(kPa) (出力しない場合はnull)
        /// </summary>
        public float? SAPPressure { get; set; }

        /// <summary>
        /// レバーサ出力値 (1:前進, 0:中立、出力しない場合はnull)
        /// </summary>
        public int? Reverser { get; set; }
    }
}
