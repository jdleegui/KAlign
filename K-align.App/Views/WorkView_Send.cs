using System;
using System.Drawing;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;
using KAlign.Core.Engine;
using KAlign.Core.Server;
using KAlign.Core.Transfer;

namespace KAlign.App
{
    /// <summary>장비 전송 화면 (ui_spec 2.16). 보정 NC 를 라벨(전송일자·생성일자·공정·호기)을 붙여 보관하고, 설정에 따라 설비 폴더나 FOCAS 로 보낸다.</summary>
    internal class WorkView_Send : UserControl
    {
        private const long MaxSize = 104857600;
        private readonly MachineControl machine;
        internal readonly RichTextBox richTextBoxStatus;

        public WorkView_Send()
        {
            Size = new Size(736, 466);
            BackColor = Color.White;
            machine = new MachineControl { Dock = DockStyle.Fill };
            richTextBoxStatus = new RichTextBox
            {
                Dock = DockStyle.Fill, BorderStyle = BorderStyle.None, ReadOnly = true, BackColor = ThemeColors.crCardFill, ForeColor = ThemeColors.crText,
                Font = UiKit.Body
            };
            Panel statusFrame = UiKit.Framed(richTextBoxStatus);
            statusFrame.Dock = DockStyle.Bottom;
            statusFrame.Height = 150;
            var statusWrap = new Panel { Dock = DockStyle.Bottom, Height = 150 + 28, Padding = new Padding(14, 0, 14, 14), BackColor = Color.White };
            statusFrame.Dock = DockStyle.Fill;
            statusWrap.Controls.Add(statusFrame);
            Controls.Add(machine);
            Controls.Add(statusWrap);
            machine.SetMachineName(getOperationName());
            VisibleChanged += delegate
            {
                if (Visible) machine.SetMachineName("0" + getOperationName());
                else AppEnv.Session.FinalSendMode = false;   // 전송 화면을 떠나면 최종 측정 전송 상태를 해제한다(원본과 같음)
            };
        }

        private static string getOperationName()
        {
            return AppEnv.Session.LineName + "-" + AppEnv.Session.UnitNumber;
        }

        public async void onSend(object sender, EventArgs e)
        {
            await SendAsync();
        }

        private bool _sending;

        internal async Task SendAsync()
        {
            if (_sending) { addTextToStatus("* 이미 전송 중입니다.", ThemeColors.crText); return; }
            _sending = true;
            try
            {
                string text = await UploadResultAsync();
                if (text == null) OutputLog.Write("전송 성공");
                else OutputLog.Write("전송 실패 : " + text);
            }
            finally { _sending = false; }
        }

        /// <summary>
        /// 두 갈래다.
        ///  보정 전송: 파일 검증 후 TransferService 로 보관·설비 전송을 하고, 그 뒤 상위 서버에 결과를 보고한다.
        ///  최종 측정 전송(FinalSendMode): 보정하지 않고 지금 측정 결과만 상위 서버에 보낸다. 설비로는 아무것도 보내지 않는다.
        /// 서버가 실패해도 보관과 설비 전송 결과는 그대로 둔다.
        /// </summary>
        private async Task<string> UploadResultAsync()
        {
            var s = AppEnv.Session;
            if (s.FinalSendMode) return await SendServerOnlyAsync(s, true);
            string msg;
            if ((msg = Check(s.CoordinatePath, "좌표계 보정 파일(수정전)이 로드되지 않았거나 {0} 경로에 존재하지 않습니다.")) != null) return msg;
            if ((msg = Check(s.LastSavedCoordinatePath, "좌표계 보정 파일(수정후)이 저장되지 않았거나 {0} 경로에 존재하지 않습니다.")) != null) return msg;
            if ((msg = Check(s.FeaturePath, "개별 보정 파일(수정전)이 로드되지 않았거나 {0} 경로에 존재하지 않습니다.")) != null) return msg;
            // 원본 문구 그대로: 수정후 파일 검증인데 '수정전'으로 표기되어 있다
            if ((msg = Check(s.LastSavedFeaturePath, "개별 보정 파일(수정전)이 저장되지 않았거나 {0} 경로에 존재하지 않습니다.")) != null) return msg;
            if ((msg = CheckSize(s.CoordinatePath, "좌표계 보정 파일(수정전)의 크기({0})가 최대사이즈(104857600) 넘었습니다..")) != null) return msg;
            if ((msg = CheckSize(s.LastSavedCoordinatePath, "좌표계 보정 파일(수정후)의 크기({0})가 최대사이즈(104857600) 넘었습니다.")) != null) return msg;
            if ((msg = CheckSize(s.FeaturePath, "개별 항목 보정 파일(수정전)의 크기({0})가 최대사이즈(104857600) 넘었습니다.")) != null) return msg;
            if ((msg = CheckSize(s.LastSavedFeaturePath, "개별 항목 보정 파일(수정후)의 크기({0})가 최대사이즈(104857600) 넘었습니다.")) != null) return msg;
            if ((msg = CheckSize(s.CmmCopyPath, "측정 파일의 크기({0})가 최대사이즈(104857600) 넘었습니다.")) != null) return msg;

            var cfg = TransferConfig.From(AppEnv.Config, AppEnv.DataDir);
            var job = TransferJobBuilder.From(s);
            addTextToStatus("* 전송을 시작합니다. " + job.Machine + " / 전송일시 " + job.SentAt.ToString("yyyy-MM-dd HH:mm:ss"), ThemeColors.crText);
            foreach (var f in job.Files)
                addTextToStatus("  - " + f.Program + " (" + f.Kind + ") 생성 " + f.CreatedAt.ToString("yyyy-MM-dd HH:mm:ss") + "  SN=" + (f.Sn.Length > 0 ? f.Sn : "없음"), ThemeColors.crText);
            if (job.MachineMismatch)
                addTextToStatus("* 주의: 선택한 호기와 NC 시리얼의 호기(" + job.Machine + ")가 다릅니다. 설비로는 보내지 않고 보관만 합니다.", ThemeColors.crDanger);

            machine.Run();
            TransferReport rep;
            try { rep = await Task.Run(() => new TransferService(cfg).Run(job)); }
            finally { machine.Run(false); }

            foreach (var r in rep.Results)
                addTextToStatus("* " + TransferService.Describe(r), r.Skipped || r.Ok ? ThemeColors.crText : ThemeColors.crDanger);
            addTextToStatus("* 전송 이력: " + cfg.LogFile, ThemeColors.crText);

            if (!rep.Ok)
            {
                var bad = rep.Results.Find(x => !x.Ok && !x.Skipped);
                return bad != null ? bad.Message : "보관이 꺼져 있어 전송할 수 없습니다.";
            }
            // 설비에 NC 가 올라간 기록(어느 호기에 어떤 NC 시리얼을 언제). 전송이 성공했을 때만 남긴다.
            string note = "장비전송 (" + (rep.ReachedMachine ? "설비 전송 성공" : "보관만, 설비 전송 꺼짐") + ")";
            var rec = s.RecordApply("send", note);
            addTextToStatus("* NC 반영 기록: " + rec.Machine + " " + rec.CoordAfterSn + " / " + rec.FeatureAfterSn + " (" + rec.At.ToString("yyyy-MM-dd HH:mm:ss") + ")", ThemeColors.crText);
            addTextToStatus(rep.ReachedMachine ? "* 전송을 마쳤습니다." : "* 보관을 마쳤습니다. 설비로 보내려면 Config.ini 의 [TransferFolder] 또는 [TransferFocas] 를 켜세요.", ThemeColors.crText);
            await ReportToServerAsync(s, false);
            return null;
        }

        /// <summary>최종 측정 전송. 서버 결과가 곧 전송 결과다.</summary>
        private async Task<string> SendServerOnlyAsync(AlignSession s, bool finalMode)
        {
            var sc = ServerConfig.From(AppEnv.Config, AppEnv.DataDir);
            if (!sc.Enabled) return "상위 서버 전송이 꺼져 있습니다. Config.ini [ResultFile] 에서 Enabled = True 와 Address 를 설정하세요.";
            string reason = await ReportToServerAsync(s, finalMode);
            return reason;
        }

        /// <summary>
        /// 상위 서버에 보고한다. 서버가 꺼져 있으면 조용히 건너뛴다. 못 보내면 대기함에 넣고 알린다.
        /// 성공하거나 대기함에 넣었으면 null, 실패면 사유를 돌려준다. (보정 전송에서는 돌려준 값을 쓰지 않는다.)
        /// </summary>
        private async Task<string> ReportToServerAsync(AlignSession s, bool finalMode)
        {
            var client = AppEnv.NewServerClient();
            if (!client.Config.Enabled) return null;
            string err;
            ServerReport rep = ServerReportBuilder.Build(s, finalMode, out err);
            if (rep == null) { addTextToStatus("* 서버 전송 실패 : " + err, ThemeColors.crDanger); return err; }
            addTextToStatus("* 상위 서버로 보냅니다. " + client.Config.HostAndPort + "  장비 " + rep.EquipCd + "  시리얼 " + rep.SerialNo + "  구분 " + rep.FinalType
                            + "  전체 " + rep.AllCnt + " / 성공 " + rep.OkCnt + " / 실패 " + rep.NgCnt, ThemeColors.crText);
            machine.Run();
            ServerOutcome o;
            try { o = await Task.Run(() => client.Send(rep)); }
            finally { machine.Run(false); }
            bool bad = o.State == ServerState.Failed || o.State == ServerState.Queued;
            addTextToStatus("* 서버 " + (o.State == ServerState.Sent ? "전송 성공" : o.State == ServerState.Queued ? "전송 보류" : "전송 실패") + " : " + o.Message, bad ? ThemeColors.crDanger : ThemeColors.crText);
            if (o.State == ServerState.Failed) return o.Message;
            if (o.State == ServerState.Queued && finalMode) return o.Message;   // 최종 측정 전송은 서버가 전부이므로 보류도 알린다
            return null;
        }

        private string Check(string path, string format)
        {
            if (!string.IsNullOrEmpty(path) && File.Exists(path)) return null;
            string m = string.Format(format, path);
            addTextToStatus(m, ThemeColors.crDanger);
            return m;
        }

        private string CheckSize(string path, string format)
        {
            long len = new FileInfo(path).Length;
            if (len <= MaxSize) return null;
            string m = string.Format(format, len);
            addTextToStatus(m, ThemeColors.crDanger);
            return m;
        }

        public void addTextToStatus(string text, Color color)
        {
            int start = richTextBoxStatus.TextLength;
            richTextBoxStatus.AppendText(text + Environment.NewLine);
            richTextBoxStatus.Select(start, richTextBoxStatus.TextLength - start);
            richTextBoxStatus.SelectionColor = color;
            richTextBoxStatus.Select(richTextBoxStatus.TextLength, 0);
            richTextBoxStatus.SelectionColor = Color.Black;
            richTextBoxStatus.ScrollToCaret();
        }
    }
}
