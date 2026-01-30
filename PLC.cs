using log4net;
using log4net.Config;
using Microsoft.Extensions.Configuration;
using Modbus.Data;
using Modbus.Device; // from NModbus4
using NModbus;
using NModbus.Data;
using System;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
namespace PLCConnection
{
    public class PLC
    {
        private static readonly ILog Logger = LogManager.GetLogger(typeof(Program));
        public static string GetDMCNumber()
        {
            Logger.Info("GetDMCNumber");
            var config = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: false, reloadOnChange: true)
            .Build();

            string plcIp = config.GetSection("PLC")["IpAddress"]!;//  "10.168.158.230"; // PLC IP address
            int port = Convert.ToInt16(config.GetSection("PLC")["Port"]);              // Modbus TCP port
            byte SlaveId = Convert.ToByte(config.GetSection("PLC")["SlaveId"]);

            ushort StartAddress = config.GetSection("PLC").GetValue<ushort>("StartAddress");
            ushort RegisterCount = config.GetSection("PLC").GetValue<ushort>("RegisterCount");
            //ushort StartAddress = Convert.ushort(config.GetSection("PLC")["StartAddress"]);
            //"StartAddress": 510,
            // "RegisterCount": 5


            string DMC = "";

            try
            {
                using (TcpClient client = new TcpClient(plcIp, port))
                {
                    // Create Modbus master
                    var modbusMaster = ModbusIpMaster.CreateIp(client);

                    byte slaveId = SlaveId;  // Unit ID (often 1)
                    ushort startAddress = StartAddress; // D510
                    ushort numRegisters = RegisterCount;   // D510–D514

                    // Read holding registers
                    ushort[] registers = modbusMaster.ReadHoldingRegisters(slaveId, startAddress, numRegisters);
                    byte[] bytes = new byte[registers.Length * 2];
                    Buffer.BlockCopy(registers, 0, bytes, 0, bytes.Length);

                    for (int i = 0; i < registers.Length; i++)
                    {
                        // Swap high/low bytes
                        bytes[i * 2] = (byte)(registers[i] & 0xFF);      // low
                        bytes[i * 2 + 1] = (byte)(registers[i] >> 8);         // high
                    }

                    DMC = Encoding.ASCII.GetString(bytes).TrimEnd('\0');

                    Logger.Info("DMC=" + DMC);
                }

            }
            catch (Exception ex)
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine("Error connecting to PLC: " + ex.Message);

                Logger.Error(ex);
            }
            return DMC;
        }

        public void CreateServer()
        {
            const int PORT = 502;          // Modbus TCP port
            const int UNIT_ID = 1;          // Modbus slave ID
            const int DMC_TAG_ADDRESS = 10; // e.g., Modbus address 40011 (0-based index = 10)
            const int DMC_LENGTH = 10;

            var factory = new ModbusFactory();

            var listener = new TcpListener(IPAddress.Any, PORT); // use 5020 for non-admin dev
            listener.Start();
            Console.WriteLine($"[PLC Sim] Modbus TCP Server started on port {PORT}");
            Console.WriteLine($"[PLC Sim] DMC Tag address: {40001 + DMC_TAG_ADDRESS}");
            Console.WriteLine($"[PLC Sim] Coil 0 = Cycle Bit | Coil 1 = Heartbeat Bit");



            var network = factory.CreateSlaveNetwork(listener);

            // create the data store and slave
            NModbus.ISlaveDataStore store = new SlaveDataStore();
            var slave = factory.CreateSlave(UNIT_ID, store);
            network.AddSlave(slave);

            // background thread that updates holding registers with ASCII DMC bytes
            //var t = new Thread(() => UpdateDmc(store)) { IsBackground = true };
            //t.Start();

            //new Thread (() => UpdateDmc(store)) { IsBackground = true }.Start();
            new Thread(() => MonitorHeartbeat(store)) { IsBackground = true }.Start();

            new Thread(() => SimulateCycle_word(store)) { IsBackground = true }.Start();



            // start the slave network (blocks)
            network.ListenAsync().Wait();
        }

        private static void MonitorHeartbeat(ISlaveDataStore store)
        {
            const int HEARTBEAT_COIL = 3500;
            bool lastHeartbeat = false;
            DateTime lastChangeTime = DateTime.Now;

            while (true)
            {
                bool current = store.CoilDiscretes.ReadPoints(HEARTBEAT_COIL, 1)[0];

                if (current != lastHeartbeat)
                {
                    lastHeartbeat = current;
                    lastChangeTime = DateTime.Now;
                    //Logger.Info($"[PLC Sim] Heartbeat toggled ::: {current}");
                }

                // Detect timeout (if Python stops updating)
                if ((DateTime.Now - lastChangeTime).TotalSeconds > 3)
                {
                    Logger.Warn("[PLC Sim] !!! Heartbeat timeout detected!");
                }

                Thread.Sleep(2000);
            }
        }

        private static void SimulateCycle(ISlaveDataStore store)
        {
            const int CYCLE_COIL = 0;
            const int CYCLE_TIME_MS = 8000; // cycle duration
            const int IDLE_TIME_MS = 1000;  // delay before next start

            while (true)
            {
                GetDmc(store);
                store.CoilDiscretes.WritePoints(CYCLE_COIL, new bool[] { true });
                Logger.Info("[PLC Simulator] ---> Cycle START");
                Thread.Sleep(CYCLE_TIME_MS);

                // ---- STOP ----
                store.CoilDiscretes.WritePoints(CYCLE_COIL, new bool[] { false });
                Logger.Info("[PLC Simulator] ---> Cycle STOP");
                Thread.Sleep(IDLE_TIME_MS);
            }
        }

        private static void SimulateCycle_word(ISlaveDataStore store)
        {
            const int CYCLE_COIL = 3501;
            const int CYCLE_TIME_MS = 8000; // cycle duration
            const int IDLE_TIME_MS = 3000;  // delay before next start

            while (true)
            {
                //GetDmc(store);

                store.CoilDiscretes.WritePoints(CYCLE_COIL, new bool[] { true });
                Logger.Info("[PLC Simulator] ---> Cycle START");
                Thread.Sleep(CYCLE_TIME_MS);


                // ---- STOP ----
                GetDmc(store); // As per logic create DMC number before stop cycle
                store.CoilDiscretes.WritePoints(CYCLE_COIL, new bool[] { false });
                Logger.Info("[PLC Simulator] ---> Cycle STOP");
                Thread.Sleep(IDLE_TIME_MS);
            }
        }


        static void UpdateDmc(NModbus.ISlaveDataStore store)
        {
            const int DMC_TAG_ADDRESS = 10;
            const int DMC_LENGTH = 10;
            var random = new Random();
            while (true)
            {
                string dmc = "DMC" + random.Next(10000, 99999);

                // Convert to ASCII and then to ushort[] for registers
                var ascii = Encoding.ASCII.GetBytes(dmc);
                var regs = new ushort[DMC_LENGTH];
                for (int i = 0; i < ascii.Length; i++)
                    regs[i] = ascii[i];

                // ✅ Write to Holding Registers starting at configured address
                store.HoldingRegisters.WritePoints(DMC_TAG_ADDRESS, regs);

                Console.WriteLine($"[PLC Sim] Updated DMC at 40001@{DMC_TAG_ADDRESS} :: {dmc}");
                Thread.Sleep(5000); // Update every 5 seconds
            }
        }

        static void GetDmc(NModbus.ISlaveDataStore store)
        {
            const int DMC_TAG_ADDRESS = 40001;
            const int DMC_LENGTH = 10;
            var random = new Random();

            string dmc = "DMC" + random.Next(10000, 99999);

            // Convert to ASCII and then to ushort[] for registers
            var ascii = Encoding.ASCII.GetBytes(dmc);
            var regs = new ushort[DMC_LENGTH];
            for (int i = 0; i < ascii.Length; i++)
                regs[i] = ascii[i];

            // ✅ Write to Holding Registers starting at configured address
            store.HoldingRegisters.WritePoints(DMC_TAG_ADDRESS, regs);

            Console.WriteLine($"[PLC Sim] Updated DMC at @{DMC_TAG_ADDRESS} :: {dmc}");
            //Thread.Sleep(5000); // Update every 5 seconds

        }
    }
}

