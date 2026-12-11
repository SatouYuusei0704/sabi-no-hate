namespace SabiNoHate
{
    /// <summary>中央の鐘。嵐を待たずに主を呼び出す。</summary>
    public sealed class Bell : Interactable
    {
        public override float HoldSeconds => 1.2f;
        public override bool Usable(PlayerCharacter player) => !Expedition.Current.KingStage;
        public override string Prompt(PlayerCharacter player)
        {
            int left = Expedition.Current.Guardians.Count;
            return left > 0 ? $"[F] 長押しで主を呼ぶ(守護者があと {left} 体。報酬は手に入らなくなる)" : "[F] 長押しで主を呼ぶ";
        }
        public override void Use(PlayerCharacter player) => Expedition.Current.BeginKing();
    }
}
