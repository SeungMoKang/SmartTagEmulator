using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace TCPClientTest
{
    public partial class Form1 : Form
    {

        public Form1()
        {
            InitializeComponent();
        }

        TcpClient _tc;
        NetworkStream _stream;


        public const int MAX_RESPONSE_TIME = 3000; //2000;

        private Socket socket = null;
        private bool _serviceEnabled = false;

        private string Host = "127.0.0.1";
        private int Port = 13002;

        private CancellationTokenSource _cts;
        private async Task ServiceRunAsync3()
        {
            _serviceEnabled = true;
                 
            if (_cts != null)
                _cts.Cancel();
            _cts = new CancellationTokenSource();
            var _ct = _cts.Token;

            var task = Task.Factory.StartNew(async (state) =>
            {
                var ct = (CancellationToken)state;
                DateTime statusTime = DateTime.Now;

                this.socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
                while (true)
                {
                    if (ct.IsCancellationRequested)
                        break;
                    try
                    {
                        if (!_serviceEnabled)
                        {
                            await Task.Delay(3000, ct);
                            continue;
                        }
                        
                        if (!this.socket.Connected)
                        {
                            this.socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
                            var taskSocket = this.socket.ConnectTaskAsync(IPAddress.Parse(Host), Port);
                            if (await Task.WhenAny(taskSocket, Task.Delay(MAX_RESPONSE_TIME)) == taskSocket)
                            {
                                if (!this.socket.Connected)
                                    this.socket.Close();
                            }
                        }

                        // 데이터 전송
                        byte[] data = new byte[820];
                        //int offset = 0;

                        string val = "20160128134812";
                        byte[] sendDate = Encoding.UTF8.GetBytes(val);
                        int offset = ByteCopy(sendDate, 0, data); // 1

                        val = "DEVO001";
                        byte[] deviceId = Encoding.UTF8.GetBytes(val);
                        offset = ByteCopy(deviceId, offset, data);

                        val = "T";// "R" : 공정보고 Flag, "T" 트래킹 Flag 
                        byte[] kind = Encoding.UTF8.GetBytes(val);
                        offset = ByteCopy(kind, offset, data);

                        val = "20160128134812";
                        byte[] reportingDate = Encoding.UTF8.GetBytes(val);
                        offset = ByteCopy(reportingDate, offset, data);

                        //byte[] tracking = new byte[720];

                        //한공정당 20byte
                        //SEQ(4) + Car_Type(3) + 공백(1) + Body no(6) + 공백(2) + Tracking Type(1) + spare(3)"
                        //0001B0F 123456  0   
                        val = "T1";
                        byte[] lineCode = Encoding.UTF8.GetBytes(val);
                        offset = ByteCopy(lineCode, offset, data);

                        string trackingMsg = ("0001B0F 123456  0   ");
                        string trackingMsg2 = string.Empty;
                        for (int i = 0; i < 38; i++)
                        {
                            trackingMsg2 += string.Concat(trackingMsg);
                        }
                        //string trackingMsg2 = trackingMsg.PadRight(720);
                        byte[] tracking = Encoding.UTF8.GetBytes(trackingMsg2);
                        offset = ByteCopy(tracking, offset, data);

                        val = "10";
                        byte[] bufferCount = Encoding.UTF8.GetBytes(val);
                        offset = ByteCopy(bufferCount, offset, data);

                        string spareMsg = "";
                        string spareMsg2 = spareMsg.PadRight(20);
                        byte[] spare = Encoding.UTF8.GetBytes(spareMsg2);
                        offset = ByteCopy(spare, offset, data);

                        if (data.Length == await this.socket.SendTaskAsync(data, 0, data.Length))
                        {
                            Console.WriteLine($"Send : \"{Encoding.UTF8.GetString(data)}\"");
                            socket.Close();
                        }

                        await Task.Delay(3000, ct);
                    }
                    catch (Exception ex)
                    {
                        Debug.WriteLine("TCPClientTest Exception {0}", ex.Message);
                        await Task.Delay(3000);

                        if (!_serviceEnabled)
                            break;

                        if (!socket.Connected)
                            this.socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
                    }

                    await Task.Delay(100, ct);
                }
            }, _ct, _ct).Unwrap();
        }

        private async Task ServiceRunAsync2()
        {
            try
            {
                _stream = _tc.GetStream();

                int length = 0;

                byte[] headerBytes = new byte[8];
                length = await _stream.ReadAsync(headerBytes, 0, headerBytes.Length);
                long packetSize = BitConverter.ToInt64(headerBytes, 0);

                headerBytes = new byte[4];
                length = await _stream.ReadAsync(headerBytes, 0, headerBytes.Length);
                var installType = BitConverter.ToInt32(headerBytes, 0);

                headerBytes = new byte[4];
                length = await _stream.ReadAsync(headerBytes, 0, headerBytes.Length);
                var updateVersion = BitConverter.ToInt32(headerBytes, 0);

                headerBytes = new byte[4];
                length = await _stream.ReadAsync(headerBytes, 0, headerBytes.Length);
                var command = BitConverter.ToInt32(headerBytes, 0);

                headerBytes = new byte[4];
                length = await _stream.ReadAsync(headerBytes, 0, headerBytes.Length);
                var fileCount = BitConverter.ToInt32(headerBytes, 0);

                headerBytes = new byte[4];
                length = await _stream.ReadAsync(headerBytes, 0, headerBytes.Length);
                var filePathLen = BitConverter.ToInt32(headerBytes, 0);

                headerBytes = new byte[filePathLen];
                length = await _stream.ReadAsync(headerBytes, 0, headerBytes.Length);
                var filePath = Encoding.Default.GetString(headerBytes);

                headerBytes = new byte[4];
                length = await _stream.ReadAsync(headerBytes, 0, headerBytes.Length);
                var fileSizeLen = BitConverter.ToInt32(headerBytes, 0);

                headerBytes = new byte[fileSizeLen];
                length = await _stream.ReadAsync(headerBytes, 0, headerBytes.Length);
                var strfileSize = Encoding.Default.GetString(headerBytes);
                var fileSize = Convert.ToInt64(strfileSize);

                //10.파일 이름 CSV 길이 = [Size 4 byte, value: 28 { 파일 이름 CSV 길이} ]
                headerBytes = new byte[4];
                length = await _stream.ReadAsync(headerBytes, 0, headerBytes.Length);
                var fileNameLen = BitConverter.ToInt32(headerBytes, 0);

                //11.파일 이름 CSV 끝자리 콤마 제거 = [Size 28 byte '파일 이름 CSV 길이', value: 'file.txt,file1.txt,file2.txt']
                headerBytes = new byte[fileNameLen];
                length = await _stream.ReadAsync(headerBytes, 0, headerBytes.Length);
                var fileName = Encoding.UTF8.GetString(headerBytes);

                int readSize = 10485760;

                long totalReadLen = 0;
                var mapFolder = Path.Combine(Application.StartupPath);
                while (totalReadLen < fileSize)
                {
                    byte[] buffer = new byte[fileSize];
                    length = await _stream.ReadAsync(buffer, 0, buffer.Length);

                    if (totalReadLen + readSize > fileSize)
                        readSize = (int)(fileSize - totalReadLen);

                    using (FileStream fs = new FileStream(mapFolder + "\\" + fileName, FileMode.Append))
                    {
                        fs.Write(buffer, 0, buffer.Length);
                    }
                    totalReadLen += readSize;
                }
            }
            catch (Exception ex)
            {
                throw ex;
            }
        }

        private async Task ServiceRunAsync()
        {
            try
            {
                while (_tc.Connected)
                {
                    _stream = _tc.GetStream();

                    int length = 0;

                    //1.패킷 전체 사이즈 = [Size 8 byte, value: 3135]
                    byte[] bytes = new byte[8];
                    length = await _stream.ReadAsync(bytes, 0, bytes.Length);

                    long packetSize = BitConverter.ToInt64(bytes, 0);
                    byte[] buffer = new byte[packetSize];

                    length = 0;
                    while ((length = _stream.Read(buffer, 0, buffer.Length)) != 0)
                    {
                        Console.WriteLine("Hello");

                        int offset = 0;

                        //2.Install Type = [Size 4 byte, value: 3]
                        byte[] headerBytes = new byte[4];
                        Array.Copy(buffer, offset, headerBytes, 0, headerBytes.Length);
                        headerBytes.CopyTo(buffer, offset);
                        var installType = BitConverter.ToInt32(headerBytes, 0);

                        //3.Update Version = [Size 4 byte, value: 0 미구현]
                        offset += headerBytes.Length;
                        headerBytes = new byte[4];
                        Array.Copy(buffer, offset, headerBytes, 0, headerBytes.Length);
                        var updateVersion = BitConverter.ToInt32(headerBytes, 0);

                        //4.Command = [Size 4 byte, value: 1]
                        offset += headerBytes.Length;
                        headerBytes = new byte[4];
                        Array.Copy(buffer, offset, headerBytes, 0, headerBytes.Length);
                        var command = BitConverter.ToInt32(headerBytes, 0);

                        //5.파일 전송 카운트 = [Size 4 byte, value: 1]
                        offset += headerBytes.Length;
                        headerBytes = new byte[4];
                        Array.Copy(buffer, offset, headerBytes, 0, headerBytes.Length);
                        var fileCount = BitConverter.ToInt32(headerBytes, 0);

                        //6.파일 배포 경로 스트링 사이즈 = [Size 4 byte, value: 27 { 파일 경로 스트링 Length} ]
                        offset += headerBytes.Length;
                        headerBytes = new byte[4];
                        Array.Copy(buffer, offset, headerBytes, 0, headerBytes.Length);
                        var filePathLen = BitConverter.ToInt32(headerBytes, 0);

                        //7.파일 배포 경로 스트링 = [Size 27 byte '파일 경로 스트링 Length', value: "/home/syscon/syscon_publish"]
                        offset += headerBytes.Length;
                        headerBytes = new byte[filePathLen];
                        Array.Copy(buffer, offset, headerBytes, 0, headerBytes.Length);
                        var filePath = Encoding.Default.GetString(headerBytes);

                        //8.파일 사이즈 CSV 길이 = [Size 4 byte, value: 12 { 파일 사이즈 CSV 길이 } ]
                        offset += headerBytes.Length;
                        headerBytes = new byte[4];
                        Array.Copy(buffer, offset, headerBytes, 0, headerBytes.Length);
                        var fileSizeLen = BitConverter.ToInt32(headerBytes, 0);

                        //9.파일 사이즈 CSV 끝자리 콤마 제거 = [Size 12 byte '파일 사이즈 CSV 길이', value: '2565,211,256']
                        offset += headerBytes.Length;
                        headerBytes = new byte[fileSizeLen];
                        Array.Copy(buffer, offset, headerBytes, 0, headerBytes.Length);
                        var tmp = Encoding.Default.GetString(headerBytes);
                        var fileSize = Convert.ToInt64(tmp);

                        //10.파일 이름 CSV 길이 = [Size 4 byte, value: 28 { 파일 이름 CSV 길이} ]
                        offset += headerBytes.Length;
                        headerBytes = new byte[4];
                        Array.Copy(buffer, offset, headerBytes, 0, headerBytes.Length);
                        var fileNameLen = BitConverter.ToInt32(headerBytes, 0);

                        //11.파일 이름 CSV 끝자리 콤마 제거 = [Size 28 byte '파일 이름 CSV 길이', value: 'file.txt,file1.txt,file2.txt']
                        offset += headerBytes.Length;
                        headerBytes = new byte[fileNameLen];
                        Array.Copy(buffer, offset, headerBytes, 0, headerBytes.Length);
                        var fileName = Encoding.UTF8.GetString(headerBytes);

                        //12.파일 내용 = [Size 3032 byte '파일 사이즈 Sum', value: File Binary Data]
                        offset += headerBytes.Length;
                        headerBytes = new byte[fileSize];
                        Array.Copy(buffer, offset, headerBytes, 0, headerBytes.Length);
                        var fileContent = Encoding.UTF8.GetString(headerBytes);
                        Console.WriteLine("Content : " + fileContent);

                        int readSize = 10485760;
                        long totalReadLen = 0;
                        var mapFolder = Path.Combine(Application.StartupPath);

                        if (File.Exists(mapFolder + "\\" + fileName))
                            File.Delete(mapFolder + "\\" + fileName);

                        while (totalReadLen < fileSize)
                        {
                            if (totalReadLen + readSize > Convert.ToInt64(fileSize))
                                readSize = (int)(fileSize - totalReadLen);

                            using (FileStream fs = new FileStream(mapFolder + "\\" + fileName, FileMode.Append))
                            {
                                fs.Write(headerBytes, 0, headerBytes.Length);
                            }
                            totalReadLen += readSize;
                        }
                    }

                    await Task.Delay(100);
                }
            }
            catch (Exception ex)
            {
                throw ex;
            }
        }

        private void btnConnect_Click(object sender, EventArgs e)
        {
            if (_tc != null)
            {
                _stream.Close();
                _tc.Close();
                _tc = null;
            }
            _tc = new TcpClient("127.0.0.1", 13001);

            if (_tc.Connected)
            {
                Task task = ServiceRunAsync3();
                task.ContinueWith((prevTask) =>
                {
                    if (prevTask.IsFaulted)
                    {
                        foreach (var ex in prevTask.Exception.Flatten().InnerExceptions)
                        {
                            Console.WriteLine("SysHealthChecker Service error", ex);
                        }
                    }
                    else
                    {
                        Console.WriteLine(string.Format("SysHealthChecker Service Stopped Status={0}, IsFaulted={1}, IsCanceled={2}", prevTask.Status, prevTask.IsFaulted, prevTask.IsCanceled));
                    }
                });
            }
        }

        private void btnDisConnect_Click(object sender, EventArgs e)
        {
            if (_tc != null)
            {
                _stream.Close();
                _tc.Close();
                _tc = null;
            }
        }

        private int ByteCopy(string value, int offset, byte[] dest)
        {
            byte[] buffer = Encoding.UTF8.GetBytes(value);
            int size = buffer.Length;
            Array.Copy(buffer, 0, dest, offset, size);

            return offset + size;
        }

        private int ByteCopy(byte[] value, int offset, byte[] dest)
        {
            int size = value.Length;
            byte[] buffer = value;
            Array.Copy(buffer, 0, dest, offset, size);

            return offset + size;
        }
    }
}
