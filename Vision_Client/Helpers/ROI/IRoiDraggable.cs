using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Vision_Client.Helpers.ROI
{
    internal interface IRoiDraggable
    {
        // 마우스 드래그로 새 ROI 추가
        void AddNewRoiFromDrag(int x, int y, int w, int h);
    }
}
