// Existing Level2 tools use these names; PlayerBackpack is the only storage.
public static class L2SharedItems {
 public static SearchItemType ToShared(L2BedroomItem t) => t switch {
 L2BedroomItem.Hanger=>SearchItemType.Hanger,L2BedroomItem.Lockpick=>SearchItemType.LockpickKit,
 L2BedroomItem.Screwdriver=>SearchItemType.Screwdriver,L2BedroomItem.Bedsheet=>SearchItemType.Bedsheet,
 L2BedroomItem.Rope=>SearchItemType.BedsheetRope,L2BedroomItem.Snack=>SearchItemType.Snack,
 L2BedroomItem.YardKey=>SearchItemType.YardKey,_=>SearchItemType.None};
 public static L2BedroomItem FromShared(SearchItemType t) => t switch {
 SearchItemType.Hanger=>L2BedroomItem.Hanger,SearchItemType.LockpickKit=>L2BedroomItem.Lockpick,
 SearchItemType.Screwdriver=>L2BedroomItem.Screwdriver,SearchItemType.Bedsheet=>L2BedroomItem.Bedsheet,
 SearchItemType.BedsheetRope=>L2BedroomItem.Rope,SearchItemType.Snack=>L2BedroomItem.Snack,
 SearchItemType.YardKey=>L2BedroomItem.YardKey,_=>L2BedroomItem.None};
}
