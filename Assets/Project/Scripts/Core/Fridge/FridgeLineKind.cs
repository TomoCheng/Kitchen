namespace Kitchen.Core.Fridge
{
	/// <summary>冰箱產線 / 格子種類（企劃書 3.1「產線模型」）。每種格子各屬一條獨立產線。</summary>
	public enum FridgeLineKind
	{
		/// <summary>普通格（隨機格）：從完整食材池抽選。</summary>
		Normal = 0,
		/// <summary>類別格：只從帶有該格類別的食材中抽選。</summary>
		Category = 1,
	}
}
