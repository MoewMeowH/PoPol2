using System;
using System.Threading;
using UnityEngine;

public class BootPoint : MonoBehaviour
{
    // 화면 비교용: 탁자 2.5D(기본) 또는 예전 2D 판
    public enum ViewMode
    {
        Flat2D,
        Table3D
    }

    [SerializeField] private ViewMode m_View = ViewMode.Table3D;

    private async void Awake()
    {
        try
        {
            HLog.Common.Log("Init Game!");
            await Managers.Init(Application.exitCancellationToken);
            HLog.Common.Log("Init Complete!!!");

            // 매니저 초기화가 끝난 뒤에만 화면을 만들고 판을 시작한다
            if (!Managers.TryGet<RunMgr>(out var run) || !Managers.TryGet<BattleMgr>(out var battle))
                throw new InvalidOperationException("RunMgr / BattleMgr not registered");

            if (m_View == ViewMode.Table3D)
                TableUI.Create(run, battle);
            else
                GameUI.Create(run, battle);
            run.StartRun();
        }
        catch (OperationCanceledException)
        {
            QuitWithBoot();
        }
        catch (Exception e)
        {
            // todo 안내후 게임 종료
            HLog.Common.Error($"Error!! - {e}");
            
            QuitWithBoot();
        }
    }

    private void QuitWithBoot()
    {
        if (Managers.Instance)
        {
            Managers.Instance.ReleaseAll();
        }

        // 임시
        Application.Quit();
    }
}