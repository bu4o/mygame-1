using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class Slot : MonoBehaviour
{
    public Image iconImage;
    public TextMeshProUGUI amountTxt;

    [Header("Подсветка")]
    [Tooltip("Фон слота. Если пусто, возьмётся Image на самом слоте")]
    public Image background;
    public Color normalColor = new Color(1f, 1f, 1f, 0.58f);
    public Color selectedColor = new Color(1f, 0.85f, 0.2f, 1f);
    public float selectedScale = 1.15f;

    private ItemSO heldItem;
    private int itemAmount;

    public ItemSO GetItem() => heldItem;
    public int GetAmount() => itemAmount;
    public bool HasItem() => heldItem != null;

    public void SetSelected(bool selected)
    {
        if (background == null)
            background = GetComponent<Image>();

        if (background != null)
            background.color = selected ? selectedColor : normalColor;

        transform.localScale = Vector3.one * (selected ? selectedScale : 1f);
    }

    public void SetItem(ItemSO item, int amount = 1)
    {
        heldItem = item;
        itemAmount = amount;
        UpdateSlot();
    }

    public void UpdateSlot()
    {
        if (heldItem != null)
        {
            iconImage.enabled = true;
            iconImage.sprite = heldItem.icon;
            amountTxt.text = itemAmount.ToString();
        }
        else
        {
            iconImage.enabled = false;
            amountTxt.text = "";
        }
    }

    public int AddAmount(int amountToAdd)
    {
        itemAmount += amountToAdd;
        UpdateSlot();
        return itemAmount;
    }

    public int RemoveAmount(int amountToRemove)
    {
        itemAmount -= amountToRemove;

        if (itemAmount <= 0)
            ClearSlot();
        else
            UpdateSlot();

        return itemAmount;
    }

    public void ClearSlot()
    {
        heldItem = null;
        itemAmount = 0;
        UpdateSlot();
    }
}