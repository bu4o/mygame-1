using UnityEngine;
using TMPro;

/// <summary>
/// Зона магазина. Вешается на объект с коллайдером (Is Trigger).
/// Пока игрок внутри, выброс предмета = продажа.
/// </summary>
public class itemSell : MonoBehaviour
{
    // магазин, в зоне которого сейчас стоит игрок (null, если не в магазине)
    public static itemSell Current { get; private set; }

    [Header("Ссылки")]
    public Inventory inventory;
    public money moneyManager;
    public Animator anim;

    [Header("UI")]
    [Tooltip("Маленькая панелька с ценой на Canvas")]
    public GameObject infoPanel;
    public TextMeshProUGUI infoText;

    [Header("Комиссия")]
    [Range(0f, 1f)]
    public float commission = 0.25f;

    private void Start()
    {
        if (Current != this)
            infoPanel.SetActive(false);
    }

    private void Update()
    {
        if (Current == this)
            UpdateInfo();
    }

    public bool TrySell(ItemSO item, int amount)
    {
        // предметы без цены магазин не берёт
        if (item == null || item.cost <= 0) return false;

        int earned = CalculateEarnings(item.cost * amount);
        moneyManager.AddMoney(earned);

        if (item.dropSound != null)
            AudioSource.PlayClipAtPoint(item.dropSound, transform.position);

        Debug.Log($"Продано: {item.itemName} x{amount} за {earned}");
        return true;
    }

    private int CalculateEarnings(int baseValue)
    {
        return Mathf.RoundToInt(baseValue * (1f - commission));
    }

    private void UpdateInfo()
    {
        Slot slot = inventory.SelectedSlot;
        int percent = Mathf.RoundToInt(commission * 100f);

        if (slot == null || !slot.HasItem())
        {
            infoText.text = $"Комиссия: {percent}%\nВыбери предмет";
            return;
        }

        ItemSO item = slot.GetItem();

        if (item.cost <= 0)
        {
            infoText.text = $"{item.itemName}\nНе покупается";
            return;
        }

        // цена за то количество, которое уйдёт за одно нажатие
        int amount = inventory.dropWholeStack ? slot.GetAmount() : 1;
        int price = item.cost * amount;
        int earned = CalculateEarnings(price);

        infoText.text =
            $"{item.itemName} x{amount}\n" +
            $"Цена: {price}$\n" +
            $"Комиссия: {percent}% (-{price - earned}$)\n" +
            $"Получишь: {earned}$";
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Player")) return;

        Current = this;

        if (anim != null)
            anim.SetBool("isOpen", true);

        infoPanel.SetActive(true);
        UpdateInfo();
    }

    private void OnTriggerExit(Collider other)
    {
        if (!other.CompareTag("Player")) return;

        if (anim != null)
            anim.SetBool("isOpen", false);

        Leave();
    }

    private void OnDisable()
    {
        Leave();
    }

    private void Leave()
    {
        if (Current != this) return;

        Current = null;

        if (infoPanel != null)
            infoPanel.SetActive(false);
    }
}