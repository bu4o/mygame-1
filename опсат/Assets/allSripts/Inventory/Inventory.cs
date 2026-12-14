using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;

public class Inventory : MonoBehaviour
{
    [Header("UI")]
    public GameObject Inv;
    public Text allCost;

    [Header("Player")]
    public GameObject player;

    [Header("Выброс")]
    [Tooltip("false = по 1 штуке, true = весь стак сразу")]
    public bool dropWholeStack = false;

    private readonly List<Slot> allSlots = new List<Slot>();
    private int selectedIndex;

    public Slot SelectedSlot => allSlots.Count > 0 ? allSlots[selectedIndex] : null;

    private void Awake()
    {
        allSlots.AddRange(Inv.GetComponentsInChildren<Slot>(true));
    }

    private void Start()
    {
        foreach (Slot slot in allSlots)
            slot.UpdateSlot();

        Select(0);
    }

    private void Update()
    {
        GetTotalInventoryCost();

        // если игра на паузе, не листаем и не выбрасываем
        if (Time.timeScale == 0f) return;

        HandleSelection();
        HandleDrop();
    }

    // ================= ВЫБОР СЛОТА =================

    private void HandleSelection()
    {
        Keyboard kb = Keyboard.current;
        Mouse mouse = Mouse.current;
        Gamepad pad = Gamepad.current;

        float scroll = mouse != null ? mouse.scroll.ReadValue().y : 0f;

        bool previous =
            (kb != null && kb.digit1Key.wasPressedThisFrame) ||
            (pad != null && pad.leftShoulder.wasPressedThisFrame) ||
            scroll > 0f;

        bool next =
            (kb != null && kb.digit3Key.wasPressedThisFrame) ||
            (pad != null && pad.rightShoulder.wasPressedThisFrame) ||
            scroll < 0f;

        if (previous) Select(selectedIndex - 1);
        else if (next) Select(selectedIndex + 1);
    }

    private void Select(int index)
    {
        if (allSlots.Count == 0) return;

        // по кругу: после последнего идёт первый
        selectedIndex = (index + allSlots.Count) % allSlots.Count;

        for (int i = 0; i < allSlots.Count; i++)
            allSlots[i].SetSelected(i == selectedIndex);
    }

    // ================= ВЫБРОС / ПРОДАЖА =================

    private void HandleDrop()
    {
        Keyboard kb = Keyboard.current;
        Gamepad pad = Gamepad.current;

        bool pressed =
            (kb != null && kb.qKey.wasPressedThisFrame) ||
            (pad != null && pad.dpad.left.wasPressedThisFrame);

        if (!pressed) return;

        Slot slot = SelectedSlot;
        if (slot == null || !slot.HasItem()) return;

        ItemSO item = slot.GetItem();
        int amount = dropWholeStack ? slot.GetAmount() : 1;

        // в зоне магазина продаём, иначе выбрасываем в мир
        bool sold = itemSell.Current != null && itemSell.Current.TrySell(item, amount);

        if (sold || SpawnInWorld(item, amount))
            slot.RemoveAmount(amount);
    }

    private bool SpawnInWorld(ItemSO itemSO, int amount)
    {
        if (player == null || itemSO.pickupPrefab == null) return false;

        if (itemSO.dropSound != null)
            AudioSource.PlayClipAtPoint(itemSO.dropSound, player.transform.position);

        GameObject dropped = Instantiate(
            itemSO.pickupPrefab,
            player.transform.position + Vector3.up * 1.5f + player.transform.forward,
            Quaternion.identity
        );

        Rigidbody rb = dropped.GetComponent<Rigidbody>();
        if (rb != null)
            rb.linearVelocity = player.transform.forward * 3f + Vector3.up * 2f;

        Item item = dropped.GetComponent<Item>();
        if (item != null)
        {
            item.item = itemSO;
            item.amount = amount;
        }

        return true;
    }

    // ================= ДОБАВЛЕНИЕ =================

    public int GetAvailableSpace(ItemSO itemToAdd)
    {
        int space = 0;

        foreach (Slot slot in allSlots)
        {
            if (!slot.HasItem())
                space += itemToAdd.maxStackSize;
            else if (slot.GetItem() == itemToAdd)
                space += itemToAdd.maxStackSize - slot.GetAmount();
        }

        return space;
    }

    public int AddItem(ItemSO itemToAdd, int amount)
    {
        int remaining = amount;

        foreach (Slot slot in allSlots)
        {
            if (remaining <= 0) break;
            if (!slot.HasItem() || slot.GetItem() != itemToAdd) continue;

            int add = Mathf.Min(itemToAdd.maxStackSize - slot.GetAmount(), remaining);
            if (add <= 0) continue;

            slot.AddAmount(add);
            remaining -= add;
        }

        foreach (Slot slot in allSlots)
        {
            if (remaining <= 0) break;
            if (slot.HasItem()) continue;

            int add = Mathf.Min(itemToAdd.maxStackSize, remaining);
            slot.SetItem(itemToAdd, add);
            remaining -= add;
        }

        return amount - remaining;
    }

    // ================= УТИЛИТЫ =================

    public int GetTotalInventoryCost()
    {
        int totalCost = 0;

        foreach (Slot slot in allSlots)
        {
            if (slot.HasItem())
                totalCost += slot.GetItem().cost * slot.GetAmount();
        }

        if (allCost != null)
            allCost.text = totalCost + "$";

        return totalCost;
    }

    public void ClearAllSlots()
    {
        foreach (Slot slot in allSlots)
            slot.ClearSlot();
    }
}