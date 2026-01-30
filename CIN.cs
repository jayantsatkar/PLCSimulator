using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;

namespace PLCConnection
{
    public class CIN
    {
        const int CIP_PORT = 44818;
        static Dictionary<string, object> TagDb = new()
        {
            { "MyTag1", 123 },
            { "Speed", 45.6f },
            { "Status", true }
        };

     

    }
}
