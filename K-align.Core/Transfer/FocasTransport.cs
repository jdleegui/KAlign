using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace KAlign.Core.Transfer
{
    /// <summary>
    /// FOCAS 호출 모음. 제어기 통신 한 줄마다 한 메서드다. 시험에서는 가짜 구현으로 바꿔 끼운다.
    /// 반환 값 0 은 성공(EW_OK), 그 밖의 값은 FOCAS 오류 코드다.
    /// </summary>
    public interface IFocasApi
    {
        short Connect(string host, int port, int timeoutSec, out ushort handle);
        short Disconnect(ushort handle);
        short StartDownload(ushort handle);                    // cnc_dwnstart3(type = NC 프로그램)
        short Download(ushort handle, byte[] data, int offset, ref int length);   // cnc_download3. length 는 보낼 길이 → 실제로 받아들인 길이
        short EndDownload(ushort handle);                      // cnc_dwnend3
        short Delete(ushort handle, int programNumber);        // cnc_delete
    }

    /// <summary>
    /// Fwlib32.dll(FANUC FOCAS) 호출. 이 DLL 은 설비 제조사가 제공하며 이 앱은 포함하지 않는다.
    /// 앱과 같은 폴더(또는 PATH)에 32비트 Fwlib32.dll 과 Fwlibe1.dll 을 두면 된다. 없으면 호출할 때 "DLL 없음"으로 알려 주고 앱은 계속 동작한다.
    /// 아직 실제 제어기에 연결해 확인하지 않았다. 현장 연결 때 FocasTransport 의 Probe 로 먼저 확인한다.
    /// </summary>
    public class FocasNative : IFocasApi
    {
        [DllImport("Fwlib32.dll", CallingConvention = CallingConvention.Winapi, CharSet = CharSet.Ansi)]
        static extern short cnc_allclibhndl3(string ip, ushort port, int timeout, out ushort handle);
        [DllImport("Fwlib32.dll", CallingConvention = CallingConvention.Winapi)]
        static extern short cnc_freelibhndl(ushort handle);
        [DllImport("Fwlib32.dll", CallingConvention = CallingConvention.Winapi)]
        static extern short cnc_dwnstart3(ushort handle, short type);
        [DllImport("Fwlib32.dll", CallingConvention = CallingConvention.Winapi)]
        static extern short cnc_download3(ushort handle, ref int length, byte[] data);
        [DllImport("Fwlib32.dll", CallingConvention = CallingConvention.Winapi)]
        static extern short cnc_dwnend3(ushort handle);
        [DllImport("Fwlib32.dll", CallingConvention = CallingConvention.Winapi)]
        static extern short cnc_delete(ushort handle, short number);

        public short Connect(string host, int port, int timeoutSec, out ushort handle) { return cnc_allclibhndl3(host, (ushort)port, timeoutSec, out handle); }
        public short Disconnect(ushort handle) { return cnc_freelibhndl(handle); }
        public short StartDownload(ushort handle) { return cnc_dwnstart3(handle, 0); }
        public short Download(ushort handle, byte[] data, int offset, ref int length)
        {
            // 이어서 보낼 조각만 따로 담아 넘긴다(포인터 계산 없이 안전하게)
            var chunk = new byte[length];
            Buffer.BlockCopy(data, offset, chunk, 0, length);
            return cnc_download3(handle, ref length, chunk);
        }
        public short EndDownload(ushort handle) { return cnc_dwnend3(handle); }
        public short Delete(ushort handle, int programNumber) { return cnc_delete(handle, (short)programNumber); }
    }

    /// <summary>
    /// FOCAS 전송기(Fanuc OP40). 설비 호기마다 제어기 주소를 [TransferMachines] 에서 찾아 NC 프로그램을 내려 보낸다. 기본은 꺼짐.
    /// Siemens(OP50, OP60)는 FOCAS 대상이 아니므로 건너뛴다(폴더 전송을 쓴다).
    /// 설비에는 호기가 맞는 NC 만 보낸다(호기 불일치는 TransferService 가 막는다).
    /// </summary>
    public class FocasTransport : ITransport
    {
        readonly TransferConfig _c;
        readonly IFocasApi _api;
        readonly HashSet<short> _retry = new HashSet<short>();
        public FocasTransport(TransferConfig c, IFocasApi api = null)
        {
            _c = c; _api = api ?? new FocasNative();
            foreach (string s in (c.FocasRetryCodes ?? "").Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries))
            { short v; if (short.TryParse(s, out v)) _retry.Add(v); }
        }
        public string Name { get { return "Focas"; } }

        public List<TransferResult> Send(TransferJob job)
        {
            var list = new List<TransferResult>();
            string host; int port;
            bool haveAddr = _c.TryGetMachineAddress(job.Machine, out host, out port);
            foreach (var f in job.Files)
            {
                var r = new TransferResult { Target = Name, File = f.Name, Program = f.Program, Bytes = f.Bytes, Sha1 = f.Sha1 };
                if (!_c.FocasEnabled) { r.Skipped = true; r.Message = "FOCAS 전송 꺼짐"; list.Add(r); continue; }
                if (!job.IsFanuc) { r.Skipped = true; r.Message = "Siemens 는 FOCAS 대상이 아님"; list.Add(r); continue; }
                if (!haveAddr) { r.Message = "[TransferMachines] 에 " + job.Machine + " 의 제어기 주소가 없습니다."; list.Add(r); continue; }
                r.Destination = host + ":" + port;
                var sw = Stopwatch.StartNew();
                for (int a = 1; a <= _c.Retries; a++)
                {
                    r.Attempts = a;
                    string err = TrySend(host, port, f);
                    if (err == null) { r.Ok = true; r.Message = "제어기에 내려 보냄"; break; }
                    r.Ok = false; r.Message = err;
                    if (a < _c.Retries && _c.RetryDelayMs > 0) Thread.Sleep(_c.RetryDelayMs);
                }
                r.Ms = sw.ElapsedMilliseconds;
                list.Add(r);
            }
            return list;
        }

        /// <summary>제어기에 연결만 해 보고 끊는다(설비에 아무것도 쓰지 않는다). 현장 연결 확인용.</summary>
        public string Probe(string host, int port)
        {
            ushort h = 0;
            try
            {
                short rc = _api.Connect(host, port, _c.FocasTimeoutSec, out h);
                if (rc != 0) return "연결 실패 (FOCAS 코드 " + rc + ")";
                return null;
            }
            catch (DllNotFoundException) { return "Fwlib32.dll 을 찾을 수 없습니다."; }
            catch (BadImageFormatException) { return "Fwlib32.dll 이 32비트가 아닙니다."; }
            catch (Exception ex) { return ex.Message; }
            finally { if (h != 0) try { _api.Disconnect(h); } catch { } }
        }

        /// <summary>한 파일을 한 번 보낸다. 성공이면 null, 실패면 사유.</summary>
        internal string TrySend(string host, int port, TransferFile f)
        {
            byte[] data;
            try { data = NormalizeForCnc(File.ReadAllBytes(f.Path)); }
            catch (Exception ex) { return "파일을 읽을 수 없습니다: " + ex.Message; }

            ushort h = 0;
            bool started = false;
            try
            {
                short rc = _api.Connect(host, port, _c.FocasTimeoutSec, out h);
                if (rc != 0) { h = 0; return "제어기 연결 실패 (FOCAS 코드 " + rc + ")"; }

                if (_c.FocasReplaceExisting)
                {
                    int num;
                    if (TryProgramNumber(f.Program, out num)) _api.Delete(h, num);   // 없으면 오류가 나도 무시한다
                }
                rc = _api.StartDownload(h);
                if (rc != 0) return "내려받기 시작 실패 (FOCAS 코드 " + rc + ")";
                started = true;

                int pos = 0, stall = 0;
                while (pos < data.Length)
                {
                    int len = Math.Min(_c.FocasChunk, data.Length - pos);
                    rc = _api.Download(h, data, pos, ref len);
                    if (rc == 0)
                    {
                        if (len <= 0) { if (++stall > 200) return "제어기가 데이터를 받지 않습니다."; Thread.Sleep(50); continue; }
                        stall = 0; pos += len;
                    }
                    else if (_retry.Contains(rc))
                    {
                        // 제어기 버퍼가 가득 찬 경우: 잠깐 쉬고 같은 조각을 다시 보낸다
                        if (++stall > 400) return "제어기 버퍼가 계속 가득 차 있습니다 (FOCAS 코드 " + rc + ")";
                        Thread.Sleep(25);
                    }
                    else return "전송 중 오류 (FOCAS 코드 " + rc + ", " + pos + "/" + data.Length + " 바이트)";
                }
                rc = _api.EndDownload(h);
                started = false;
                if (rc != 0) return "내려받기 종료 실패 (FOCAS 코드 " + rc + ")";
                return null;
            }
            catch (DllNotFoundException) { return "Fwlib32.dll 을 찾을 수 없습니다. 앱 폴더에 32비트 Fwlib32.dll 을 넣어 주세요."; }
            catch (BadImageFormatException) { return "Fwlib32.dll 이 32비트가 아닙니다."; }
            catch (EntryPointNotFoundException ex) { return "Fwlib32.dll 에 필요한 함수가 없습니다: " + ex.Message; }
            catch (Exception ex) { return "FOCAS 오류: " + ex.Message; }
            finally
            {
                if (started) try { _api.EndDownload(h); } catch { }
                if (h != 0) try { _api.Disconnect(h); } catch { }
            }
        }

        static bool TryProgramNumber(string prog, out int n)
        {
            n = 0;
            return !string.IsNullOrEmpty(prog) && prog.Length > 1 && (prog[0] == 'O' || prog[0] == 'o') && int.TryParse(prog.Substring(1), out n);
        }

        /// <summary>제어기에 보낼 바이트: 줄 끝을 LF 로 통일하고 한글 등 비ASCII 는 그대로 둔다. 원본 파일은 바꾸지 않는다.</summary>
        internal static byte[] NormalizeForCnc(byte[] src)
        {
            var ms = new MemoryStream(src.Length);
            int start = (src.Length >= 3 && src[0] == 0xEF && src[1] == 0xBB && src[2] == 0xBF) ? 3 : 0;   // BOM 제외
            for (int i = start; i < src.Length; i++)
            {
                if (src[i] == 0x0D) { if (i + 1 < src.Length && src[i + 1] == 0x0A) continue; ms.WriteByte(0x0A); continue; }
                ms.WriteByte(src[i]);
            }
            return ms.ToArray();
        }
    }
}
