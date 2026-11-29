using System;
using System.IO;
using System.Windows.Forms;
using TrainCrewMonitor.Api;
using TrainCrewMonitor.Common;
using TrainCrewMonitor.Features;
using TrainCrewMonitor.Features.Tasc;

namespace TrainCrewMonitor
{
    /// <summary>
    /// MainFormクラス
    /// </summary>
    public partial class MainForm : Form
    {
        private readonly TrainCrewClient client;
        private readonly StartButtonHook startButtonHook;
        private readonly TascControl tascControl;
        private readonly MonitorDisplay monitorDisplay;
        private bool savedTASCChecked = false;
        private bool savedSpeedControlChecked = false;
        private bool savedStartButtonChecked = false;

        /// <summary>
        /// コンストラクタ
        /// </summary>
        public MainForm()
        {
            InitializeComponent();

            // イベント設定
            FormClosed += MainForm_FormClosed;
            KeyDown += MainForm_KeyDown;
            CheckBox_TopMost.CheckedChanged += CheckBox_TopMost_CheckedChanged;
            CheckBox_ATOEnable.CheckedChanged += CheckBox_ATOEnable_CheckedChanged;
            CheckBox_TASCEnable.CheckedChanged += CheckBox_TASCEnable_CheckedChanged;
            RadioButton_TASC_High.CheckedChanged += RadioButton_TASC_CheckedChanged;
            RadioButton_TASC_Normal.CheckedChanged += RadioButton_TASC_CheckedChanged;
            RadioButton_TASC_Low.CheckedChanged += RadioButton_TASC_CheckedChanged;
            RadioButton_ATO_High.CheckedChanged += RadioButton_ATO_CheckedChanged;
            RadioButton_ATO_Normal.CheckedChanged += RadioButton_ATO_CheckedChanged;
            RadioButton_ATO_Low.CheckedChanged += RadioButton_ATO_CheckedChanged;

            // キー入力設定 (フォームで先にキー入力を受け取る)
            KeyPreview = true;

            // TrainCrewAPI連携設定
            client = new TrainCrewClient();

            // 機能設定
            // (各機能のイベントは生成した順に実行されるため、TASC/ATO制御→表示の順に生成する)
            startButtonHook = new StartButtonHook(Path.Combine(AppContext.BaseDirectory, "StartButtonKeys.ini"));
            tascControl = new TascControl(client, startButtonHook, CheckBox_TASCEnable, CheckBox_ATOEnable, CheckBox_TASC_SpeedControlEnable, CheckBox_ATO_StartButtonEnable);
            monitorDisplay = new MonitorDisplay(client, this, tascControl.Calculator, startButtonHook);

            // Xmlファイルの読み込み失敗を通知
            if (tascControl.Calculator.XmlLoadErrorList.Count > 0)
            {
                string fileNames = string.Join("\n", tascControl.Calculator.XmlLoadErrorList);
                MessageBox.Show($"Xmlファイルの読み込みに失敗しました。{AppInfo.Name}_Error.logを確認してください。\n\n{fileNames}");
            }

            // TrainCrewAPI連携開始
            client.Start();
        }

        /// <summary>
        /// MainForm_FormClosedイベント
        /// </summary>
        /// <param name="sender">イベント発生元</param>
        /// <param name="e">イベント引数</param>
        private void MainForm_FormClosed(object sender, FormClosedEventArgs e)
        {
            // TASC/ATO出力を初期化 (TrainCrewAPIのリソース解放より前に行う)
            tascControl.Dispose();

            // TrainCrewAPIリソース解放
            client.Dispose();

            // グローバルホック解除
            startButtonHook.Dispose();

            // 動作確認用ログ出力
            TestLog.WriteEvent("終了");
            TestLog.Close();
        }

        /// <summary>
        /// MainForm_KeyDownイベント
        /// </summary>
        /// <param name="sender">イベント発生元</param>
        /// <param name="e">イベント引数</param>
        private void MainForm_KeyDown(object sender, KeyEventArgs e)
        {
            switch (e.KeyCode)
            {
                case Keys.Escape:
                    if ((ModifierKeys & Keys.Shift) == Keys.Shift)
                    {
                        Application.Exit();
                    }
                    break;
            }
        }

        /// <summary>
        /// CheckBox_TopMost_CheckedChangedイベント
        /// </summary>
        /// <param name="sender">イベント発生元</param>
        /// <param name="e">イベント引数</param>
        private void CheckBox_TopMost_CheckedChanged(object sender, EventArgs e)
        {
            TopMost = CheckBox_TopMost.Checked;
        }

        /// <summary>
        /// CheckBox_TASCEnable_CheckedChangedイベント
        /// </summary>
        /// <param name="sender">イベント発生元</param>
        /// <param name="e">イベント引数</param>
        private void CheckBox_TASCEnable_CheckedChanged(object sender, EventArgs e)
        {
            if (CheckBox_TASCEnable.Checked)
            {
                CheckBox_TASC_SpeedControlEnable.Checked = savedSpeedControlChecked;
                CheckBox_TASC_SpeedControlEnable.Enabled = true;
                RadioButton_TASC_High.Enabled = true;
                RadioButton_TASC_Normal.Enabled = true;
                RadioButton_TASC_Low.Enabled = true;
            }
            else
            {
                savedSpeedControlChecked = CheckBox_TASC_SpeedControlEnable.Checked;
                CheckBox_TASC_SpeedControlEnable.Checked = false;
                CheckBox_TASC_SpeedControlEnable.Enabled = false;
                RadioButton_TASC_High.Enabled = false;
                RadioButton_TASC_Normal.Enabled = false;
                RadioButton_TASC_Low.Enabled = false;
            }
        }

        /// <summary>
        /// CheckBox_ATOEnable_CheckedChangedイベント
        /// </summary>
        /// <param name="sender">イベント発生元</param>
        /// <param name="e">イベント引数</param>
        private void CheckBox_ATOEnable_CheckedChanged(object sender, EventArgs e)
        {
            // CheckBoxイベント一時削除
            CheckBox_TASCEnable.CheckedChanged -= CheckBox_TASCEnable_CheckedChanged;

            if (CheckBox_ATOEnable.Checked)
            {
                savedTASCChecked = CheckBox_TASCEnable.Checked;
                // TASC無効時は保存済みの速度制御設定を維持
                if (CheckBox_TASCEnable.Checked)
                {
                    savedSpeedControlChecked = CheckBox_TASC_SpeedControlEnable.Checked;
                }

                CheckBox_TASCEnable.Checked = true;
                CheckBox_TASCEnable.Enabled = false;

                CheckBox_TASC_SpeedControlEnable.Checked = true;
                CheckBox_TASC_SpeedControlEnable.Enabled = false;

                RadioButton_TASC_High.Enabled = true;
                RadioButton_TASC_Normal.Enabled = true;
                RadioButton_TASC_Low.Enabled = true;

                CheckBox_ATO_StartButtonEnable.Checked = savedStartButtonChecked;
                CheckBox_ATO_StartButtonEnable.Enabled = true;

                RadioButton_ATO_High.Enabled = true;
                RadioButton_ATO_Normal.Enabled = true;
                RadioButton_ATO_Low.Enabled = true;
            }
            else
            {
                CheckBox_TASC_SpeedControlEnable.Checked = savedTASCChecked && savedSpeedControlChecked;
                CheckBox_TASCEnable.Checked = savedTASCChecked;

                CheckBox_TASCEnable.Enabled = true;
                CheckBox_TASC_SpeedControlEnable.Enabled = CheckBox_TASCEnable.Checked;

                RadioButton_TASC_High.Enabled = CheckBox_TASCEnable.Checked;
                RadioButton_TASC_Normal.Enabled = CheckBox_TASCEnable.Checked;
                RadioButton_TASC_Low.Enabled = CheckBox_TASCEnable.Checked;

                savedStartButtonChecked = CheckBox_ATO_StartButtonEnable.Checked;
                CheckBox_ATO_StartButtonEnable.Checked = false;
                CheckBox_ATO_StartButtonEnable.Enabled = false;

                RadioButton_ATO_High.Enabled = false;
                RadioButton_ATO_Normal.Enabled = false;
                RadioButton_ATO_Low.Enabled = false;
            }

            // CheckBoxイベント復元
            CheckBox_TASCEnable.CheckedChanged += CheckBox_TASCEnable_CheckedChanged;
        }

        /// <summary>
        /// RadioButton_TASC_CheckedChangedイベント
        /// </summary>
        /// <param name="sender">イベント発生元</param>
        /// <param name="e">イベント引数</param>
        private void RadioButton_TASC_CheckedChanged(object sender, EventArgs e)
        {
            RadioButton btn = (RadioButton)sender;

            // 選択されたRadioButtonのみ処理
            if (!btn.Checked) { return; }

            if (btn == RadioButton_TASC_High)
            {
                tascControl.Calculator.TASCPatternMode = TASCPatternMode.High;
            }
            else if (btn == RadioButton_TASC_Low)
            {
                tascControl.Calculator.TASCPatternMode = TASCPatternMode.Low;
            }
            else
            {
                tascControl.Calculator.TASCPatternMode = TASCPatternMode.Normal;
            }
        }

        /// <summary>
        /// RadioButton_ATO_CheckedChangedイベント
        /// </summary>
        /// <param name="sender">イベント発生元</param>
        /// <param name="e">イベント引数</param>
        private void RadioButton_ATO_CheckedChanged(object sender, EventArgs e)
        {
            RadioButton btn = (RadioButton)sender;

            // 選択されたRadioButtonのみ処理
            if (!btn.Checked) { return; }

            if (btn == RadioButton_ATO_High)
            {
                tascControl.Calculator.ATOPatternMode = ATOPatternMode.Recovery;
            }
            else if (btn == RadioButton_ATO_Low)
            {
                tascControl.Calculator.ATOPatternMode = ATOPatternMode.Slow;
            }
            else
            {
                tascControl.Calculator.ATOPatternMode = ATOPatternMode.Normal;
            }
        }
    }
}
