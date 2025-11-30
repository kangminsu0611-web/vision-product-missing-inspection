using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Vision_Client.Models
{
    public class InspectionStep
    {
        public int Id { get; set; }             // 번호 (1, 2, 3...)
        public bool IsOk { get; set; }          // 상태 (True: 초록, False: 빨강)
        public string Type { get; set; }        // 종류 (화상참조, 패턴검사 등) -> 아이콘 결정
        public string Name { get; set; }        // 세부 이름 (화상참조 01 등)
        public bool HasConnection { get; set; } // 오른쪽 화살표 표시 여부
    }
}
