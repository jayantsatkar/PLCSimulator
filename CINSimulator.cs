
//using System.Net;
//using System.Net.Sockets;
//using System.Text;

//namespace PLCConnection
//{
//    internal class Program
//    {
//        const int CIP_PORT = 44818;

//        static Dictionary<string, object> TagDb = new()
//        {
//            { "TestInt", 123 },
//            { "Speed",  48.5f },
//            { "IsRunning", true }
//        };

//        static void Main()
//        {
//            Console.WriteLine("CIP Simulator started on port 44818.");

//            TcpListener listener = new TcpListener(IPAddress.Any, CIP_PORT);
//            listener.Start();

//            while (true)
//            {
//                TcpClient client = listener.AcceptTcpClient();
//                Task.Run(() => HandleClient(client));
//            }
//        }

//        static void HandleClient(TcpClient client)
//        {
//            using var stream = client.GetStream();
//            byte[] buffer = new byte[4096];

//            while (true)
//            {
//                int len = stream.Read(buffer, 0, buffer.Length);
//                if (len <= 0) break;

//                byte service = buffer[0];

//                switch (service)
//                {
//                    case 0x65: // Register session
//                        SendRegisterSession(stream);
//                        break;

//                    case 0x54: // Forward open
//                        SendForwardOpen(stream);
//                        break;

//                    case 0x4C: // Read tag request
//                        HandleReadTag(stream, buffer, len);
//                        break;

//                    default:
//                        Console.WriteLine($"Unknown CIP service: 0x{service:X2}");
//                        break;
//                }
//            }
//        }

//        static void SendRegisterSession(NetworkStream stream)
//        {
//            byte[] reply =
//            {
//                0x65, 0x00,
//                0x12, 0x34, // Fake session handle
//                0x00,0x00,0x00,0x00,
//                0x00,0x00,0x00,0x00
//            };

//            stream.Write(reply);
//        }

//        static void SendForwardOpen(NetworkStream stream)
//        {
//            byte[] reply =
//            {
//                0xD4, 0x00,  // Forward open response
//                0x00,0x00,0x00,0x00,
//                0x11,0x22,0x33,0x44 // Fake connection ID
//            };

//            stream.Write(reply);
//        }

//        static void HandleReadTag(NetworkStream stream, byte[] buffer, int len)
//        {
//            // Tag name starts at byte index 2
//            string tag = Encoding.ASCII.GetString(buffer, 2, len - 2);

//            Console.WriteLine($"Read request for tag: {tag}");

//            List<byte> reply = new()
//            {
//                0xCC, // Read tag response
//                0x00  // Status = OK
//            };

//            if (!TagDb.ContainsKey(tag))
//            {
//                reply[1] = 0x05; // Error - path not found
//                stream.Write(reply.ToArray());
//                return;
//            }

//            object val = TagDb[tag];

//            if (val is int i)
//                reply.AddRange(BitConverter.GetBytes(i));

//            else if (val is float f)
//                reply.AddRange(BitConverter.GetBytes(f));

//            else if (val is bool b)
//                reply.Add((byte)(b ? 1 : 0));

//            stream.Write(reply.ToArray());
//        }
//    }
//}

