
namespace GBF.trait.TraitChara_Custom
{
    // 卡里奥斯特罗角色特质 / カリオストロキャラ特性 / Cagliostro Character Trait
public class TraitCagliostroChara : TraitChara
{
    // 唯一角色 / ユニークキャラクター / Unique character
    public override bool IsUnique => true;

    // 库存样式ID / インベントリスタイルID / Inventory style ID
    public override string IDInvStyle => "bookshelf";

    // 商店重置费用为0 / ショップリロールコスト0 / Shop reroll cost 0
    public override int CostRerollShop => 0;

    // 复制商店类型 / コピーショップタイプ / Copy shop type
    public override CopyShopType CopyShop => CopyShopType.Item; // 物品复制商店 / アイテムコピーショップ / Item copy shop

    // 商店类型 / ショップタイプ / Shop type
    public override ShopType ShopType => ShopType.Copy; // 复制商店 / コピーショップ / Copy shop

    // 价格类型 / 価格タイプ / Price type
    public override PriceType PriceType => PriceType.CopyShop;  // 复制商店价格 / コピーショップ価格 / Copy shop price

    // 不能被放逐 / 追放不可 / Cannot be banished
    public override bool CanBeBanished => false;

    // 补货天数 / 再補充日数 / Restock days
    public override int RestockDay => 14;  // 14天补货 / 14日ごとに補充 / Restock every 14 days

    // 每完成一轮炼金修行，商店追加新的可售卖物品
    // 錬金修行を1ラウンド終えるごとに新しい商品が追加される
    // Each completed alchemy round unlocks additional shop stock
    void _OnBarter()
    {
        var container = owner.things.Find("chest_merchant");
        if (container == null)
            return;

        var flags = EClass.player.dialogFlags;
        if (flags.TryGetValue("AlchemyShop1", 0) >= 1)
        {
            AddStock(container, "sulfur", 5);
            AddStock(container, "resin", 5);
            AddStock(container, "mushroom", 5);
        }
        if (flags.TryGetValue("AlchemyShop2", 0) >= 1)
        {
            AddStock(container, "crystal", 3);
            AddStock(container, "gem", 3);
            AddStock(container, "honey", 3);
        }
        if (flags.TryGetValue("AlchemyShop3", 0) >= 1)
        {
            AddStock(container, "rune", 3);
            AddStock(container, "GBF_AL_PeaShooter", 1);
            AddStock(container, "GBFchest_Gold", 1);
        }
    }

    private static void AddStock(Thing container, string id, int num)
    {
        Thing item = ThingGen.Create(id, -1, -1);
        if (item == null)
            return;
        item.SetNum(num);
        item.c_IDTState = 0;
        container.AddThing(item);
    }

    // 检查物品是否可以复制 / アイテムがコピー可能かチェック / Check if item can be copied
    public override bool CanCopy(Thing t)
    {
        // 不可出售、被盗、有符文、或有1229元素则不能复制 / 販売不可、盗品、ルーン所持、1229要素ありはコピー不可 / No sell, stolen, has rune, or has element 1229 cannot copy
        if (t.noSell || t.isStolen || t.HasRune() || t.HasElement(1229))
        {
            return false;
        }
        
        // 种子特质可以复制 / シード特性はコピー可能 / Seed traits can be copied
        if (t.trait is TraitSeed)
        {
            return true;
        }
        
        // 鱼片食物不能复制 / 魚の切り身フードはコピー不可 / Fish slice food cannot copy
        if (t.trait is TraitFoodFishSlice)
        {
            return false;
        }
        
        // 有不可复制元素则不能复制 / コピー不可要素ありはコピー不可 / Has no-copy elements cannot copy
        if (t.HasElementNoCopy())
        {
            return false;
        }
        
        // 检查插槽 / ソケットをチェック / Check sockets
        if (t.sockets != null)
        {
            foreach (int socket in t.sockets)
            {
                // 有已使用插槽则不能复制 / 使用済みソケットありはコピー不可 / Has used sockets cannot copy
                if (socket != 0)
                {
                    return false;
                }
            }
        }
        
        // 必须是已制作的物品 / クラフト済みアイテムのみ / Must be crafted item
        return t.isCrafted;
    }
}

// 瓦姬拉角色特质 / ヴァジラュラキャラ特性 / Vajra Character Trait
public class TraitVajraChara : TraitChara
{
    // 唯一角色 / ユニークキャラクター / Unique character
    public override bool IsUnique => true;

    // 不能被放逐 / 追放不可 / Cannot be banished
    public override bool CanBeBanished => false;
    
    // 补货天数 / 再入荷日数 / Restock days
    public override int RestockDay => 14;
    
    // 交易事件处理 / 取引イベント処理 / Barter event handling
    void _OnBarter()
    {
        // 获取商人容器 / 商人コンテナを取得 / Get merchant container
        var container = owner.things.Find("chest_merchant");
        if (container == null) return;
        
        // 检查任务完成标志 / 任務完了フラグをチェック / Check mission completion flag
        int hascidalamission1 = pc.GetInt("cm1end2");
        int hasClarissemission1 = pc.GetInt("Clarissemissionend1");
        
        // 如果任务完成度 >= 1 / 任務完了度が1以上の場合は / If mission completion >= 1
        if (hascidalamission1 >= 1)
        {
            // 创建侦探维纳斯道具并添加到商人容器 / 探偵ヴェナスアイテムを作成して商人コンテナに追加 / Create Detective Venase item and add to merchant container
            Thing item = ThingGen.Create("GBF_Detective_Venase", -1, -1);
            // 设置道具数量为1 / アイテム数量を1に設定 / Set item quantity to 1
            item.SetNum(1);
            //无需鉴定 / 鑑定不要 / No appraisal needed
            item.c_IDTState = 0;
            // 添加到商人容器 / 商人コンテナに追加 / Add to merchant container
            container.AddThing(item);
        }
        
        if (hasClarissemission1 >= 1)
        {
            Thing item = ThingGen.Create("GBF_AL_PeaShooter", -1, -1);
            item.SetNum(1);
            item.c_IDTState = 0;
            container.AddThing(item);
        }
    }
    
    public static bool IscaptainDialog => EClass.player.dialogFlags.TryGetValue("Vajrascaptain", 0) >= 1;

    public override bool CanInvite => IscaptainDialog;

    public override bool CanJoinParty => IscaptainDialog;

    public override bool CanJoinPartyResident => IscaptainDialog;

    public override bool CanBout => false;
}
}
