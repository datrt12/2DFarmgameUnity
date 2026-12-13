// ============================================================================
// [CHỨC NĂNG]: PlayerCurrency — Hệ thống Tiền tệ & Kinh tế
// [MODULE]:    Assets/Script/Core/Economy/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Hệ thống Tiền tệ & Kinh tế trong dự án FarmGame.
// ============================================================================
using UnityEngine;
using System;

public class PlayerCurrency : MonoBehaviour
{
    [Header("Currency")]
    [SerializeField] private int money = 500;

    public int Money => money;

    public event Action<int> OnMoneyChanged;

    public void AddMoney(int amount)
    {
        if (amount <= 0 || (long)money + amount > int.MaxValue)
            return;

        money += amount;

        OnMoneyChanged?.Invoke(money);
    }

    public bool SpendMoney(int amount)
    {
        if (amount <= 0)
            return false;

        if (money < amount)
            return false;

        money -= amount;

        OnMoneyChanged?.Invoke(money);

        return true;
    }

    public bool HasEnoughMoney(int amount)
    {
        return amount >= 0 && money >= amount;
    }

    public void SetMoney(int amount)
    {
        money = Mathf.Max(0, amount);

        OnMoneyChanged?.Invoke(money);
    }

    internal void ApplyTradeBalance(int balance) { money = balance; }
    internal void PublishTradeChange()
    {
        if(OnMoneyChanged==null)return;
        foreach(Action<int> callback in OnMoneyChanged.GetInvocationList())
            try { callback(money); } catch(Exception ex) { Debug.LogException(ex); }
    }
}
