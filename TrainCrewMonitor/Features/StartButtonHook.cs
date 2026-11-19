using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using TrainCrewMonitor.Common;

namespace TrainCrewMonitor.Features
{
    /// <summary>
    /// ATO出発ボタン入力クラス (グローバルホックによるキー入力取得)
    /// </summary>
    public sealed class StartButtonHook : IDisposable
    {
        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc lpfn, IntPtr hMod, uint dwThreadId);

        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool UnhookWindowsHookEx(IntPtr hhk);

        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern IntPtr GetModuleHandle(string lpModuleName);

        private delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);

        private const int WH_KEYBOARD_LL = 13;
        private const int WM_KEYDOWN = 0x0100;
        private const int WM_KEYUP = 0x0101;
        private readonly LowLevelKeyboardProc hookProc;
        private IntPtr hookId = IntPtr.Zero;

        private Keys leftKey;
        private Keys rightKey;

        /// <summary>
        /// 出発ボタン(左)押下判定
        /// </summary>
        public bool IsLeftKeyPressed { get; private set; }

        /// <summary>
        /// 出発ボタン(右)押下判定
        /// </summary>
        public bool IsRightKeyPressed { get; private set; }

        /// <summary>
        /// 出発ボタン押下判定 (左右同時押し)
        /// </summary>
        public bool IsPressed { get; private set; }

        /// <summary>
        /// コンストラクタ
        /// </summary>
        /// <param name="filePath">StartButtonKeys.iniのパス</param>
        public StartButtonHook(string filePath)
        {
            // INIファイルからキー設定を読み込み
            LoadKeySettings(filePath);

            // グローバルホック設定
            hookProc = HookCallback;
            hookId = SetHook(hookProc);
            if (hookId == IntPtr.Zero)
            {
                Logger.Error("ATO出発ボタンのキー入力取得エラー", new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error()));
                MessageBox.Show("ATO出発ボタンのキー入力取得に失敗しました。ATO出発ボタンは使用できません。");
            }
        }

        /// <summary>
        /// グローバルホック解除処理
        /// </summary>
        public void Dispose()
        {
            if (hookId == IntPtr.Zero) { return; }

            UnhookWindowsHookEx(hookId);
            hookId = IntPtr.Zero;
        }

        /// <summary>
        /// StartButtonKeys.ini読み込みメソッド
        /// </summary>
        /// <param name="filePath">ファイルパス</param>
        private void LoadKeySettings(string filePath)
        {
            if (File.Exists(filePath))
            {
                string[] lines = File.ReadAllLines(filePath);
                foreach (string line in lines)
                {
                    // コメント行や空行をスキップ
                    if (string.IsNullOrWhiteSpace(line) || line.TrimStart().StartsWith("#"))
                    {
                        continue;
                    }

                    // key:value 形式の設定を解析
                    string[] parts = line.Split(':');
                    if (parts.Length == 2)
                    {
                        string keyName = parts[0].Trim();
                        string keyValue = parts[1].Trim();

                        try
                        {
                            if (keyName.Equals("LeftKey", StringComparison.OrdinalIgnoreCase))
                            {
                                leftKey = (Keys)Enum.Parse(typeof(Keys), keyValue, true);
                            }
                            else if (keyName.Equals("RightKey", StringComparison.OrdinalIgnoreCase))
                            {
                                rightKey = (Keys)Enum.Parse(typeof(Keys), keyValue, true);
                            }
                        }
                        catch
                        {
                            MessageBox.Show("StartButtonKeys.iniでエラーが発生しました。");
                        }
                    }
                }
            }
            else
            {
                MessageBox.Show("StartButtonKeys.iniが見つかりませんでした。");
            }
        }

        /// <summary>
        /// グローバルホック設定
        /// </summary>
        /// <param name="proc">ホックプロシージャ</param>
        /// <returns>ホックハンドル (失敗時はIntPtr.Zero)</returns>
        private static IntPtr SetHook(LowLevelKeyboardProc proc)
        {
            using (Process curProcess = Process.GetCurrentProcess())
            using (ProcessModule curModule = curProcess.MainModule)
            {
                return SetWindowsHookEx(WH_KEYBOARD_LL, proc,
                    GetModuleHandle(curModule.ModuleName), 0);
            }
        }

        /// <summary>
        /// キー押下判定
        /// </summary>
        /// <param name="nCode">ホックコード</param>
        /// <param name="wParam">メッセージ種別</param>
        /// <param name="lParam">キー入力情報へのポインタ</param>
        /// <returns>次のホックプロシージャの戻り値</returns>
        private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0)
            {
                int vkCode = Marshal.ReadInt32(lParam);
                Keys key = (Keys)vkCode;

                if (wParam == (IntPtr)WM_KEYDOWN)
                {
                    if (key == leftKey)
                    {
                        IsLeftKeyPressed = true;
                    }
                    // 左右に同じキーが設定されていても判定する
                    if (key == rightKey)
                    {
                        IsRightKeyPressed = true;
                    }

                    if (IsLeftKeyPressed && IsRightKeyPressed)
                    {
                        IsPressed = true;
                    }
                }
                else if (wParam == (IntPtr)WM_KEYUP)
                {
                    if (key == leftKey)
                    {
                        IsLeftKeyPressed = false;
                        IsPressed = false;
                    }
                    // 左右に同じキーが設定されていても判定する
                    if (key == rightKey)
                    {
                        IsRightKeyPressed = false;
                        IsPressed = false;
                    }
                }
            }
            return CallNextHookEx(hookId, nCode, wParam, lParam);
        }
    }
}
