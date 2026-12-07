using System;
using EnhancedCarTuning.Core;

namespace EnhancedCarTuning.Appearance.Plates
{
    internal sealed class PlateSession
    {
        internal readonly PlateState State;
        private readonly GarageSession tuning;
        private PlateSettings original;
        private readonly object token=new object();
        private MenuBuy buy;private MenuBuy_Item item;private bool confirmed;
        internal PlateSession(PlateState state,GarageSession tuning) { State=state;this.tuning=tuning;original=state.Committed.Clone(); }
        internal bool CanEdit => State&&State.Supported&&tuning.CanEdit;
        internal void RebaseImported() { original=State.Committed.Clone();confirmed=false;buy=null;item=null; }
        internal void Edit(int target,Action<PlateLook> change)
        {
            if(!CanEdit)return;var draft=State.Active.Clone();
            if(target!=2)change(draft.Front);if(target!=1)change(draft.Rear);
            if(!draft.Front.Valid||!draft.Rear.Valid)return;State.Preview(draft);
        }
        internal void Reset(int target)
        { if(!CanEdit)return;var draft=State.Active.Clone();if(target!=2)draft.Front=new PlateLook();if(target!=1)draft.Rear=new PlateLook();State.Preview(draft); }
        internal void Cancel() { if(!confirmed&&State){State.Preview(original);State.SerializePreview=false;} }
        internal void AddPurchaseItems(MenuBuy target)
        {
            buy=target;item=null;if(!CanEdit||State.Active.Equals(original))return;
            item=target.AddIfNotExits(token,Configuration.TuningConfig.ChargeForChanges?300:0,true,Localization.ECTLocalization.T("Номерные знаки"),null);
        }
        internal void WrapPurchase()
        {
            if(!buy||buy.eventBuy==null)return;var callback=buy.eventBuy;
            buy.eventBuy=delegate
            {
                bool allowed=CanEdit;if(!allowed&&item){item.SetCost(0,true);buy.UpTotalCosts();}
                var chosen=allowed&&item&&item.isActive()?State.Active.Clone():original;
                State.Preview(chosen);State.SerializePreview=true;
                try { callback();State.Commit(chosen);confirmed=true; }
                catch { State.Commit(original);throw; }
                finally { if(State)State.SerializePreview=false; }
            };
        }
    }
}
