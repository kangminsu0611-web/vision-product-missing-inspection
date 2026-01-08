using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Vision_Client.Models
{
    // 작업 단계 정보
    public class WorkStep
    {
        public int StepNumber { get; set; }
        public string Name { get; set; }
        public string Description { get; set; }
        public string IconKey { get; set; }

    }
}
