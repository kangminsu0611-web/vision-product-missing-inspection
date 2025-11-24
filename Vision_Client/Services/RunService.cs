using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using Vision_Client.Common;

namespace Vision_Client.Services
{
    public class RunService
    {
        private readonly string _apiUrl = $"{Constants.ApiBaseUrl}/runs";
        private static readonly HttpClient _httpClient = new HttpClient();
    }
}
