using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using VisionSystem.Models;
using VisionSystem.Models.Frame;

namespace VisionSystem.Services.Interfaces
{
    public interface ICameraService
    {
        // 속성
        bool IsConnected { get; }

        // 메서드
        List<string> EnumerateCameras();
        bool Connect(string serialNumber);
        void Disconnect();

        // 단일 촬영 요청 (비동기 실행, 프레임은 FrameCaptured 이벤트로 전달)
        Task TriggerOnceAsync();

        // 라이브 시작/중지
        void StartLive();
        void StopLive();

        // 프레임 이벤트
        event EventHandler<VisionFrame> FrameCaptured;
    }
}