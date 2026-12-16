using System;
using System.Windows;

namespace Qingjian
{
    public sealed partial class Controller
    {
        CombinationWindow combination;
        bool combinationHidden;
        internal Func<Controller, CombinationWindow> CombinationFactory;
        internal CombinationWindow Combination { get { return combination; } }
        public void ShowCombination(bool activate = true)
        {
            if (QuickActionBlocked()) return;
            if (combination == null)
            {
                combination = CombinationFactory == null ? new CombinationWindow(this) : CombinationFactory(this);
                Store.Data.Combination.Open = true; Store.Touch(this, null);
            }
            combinationHidden = false;
            combination.ShowActivated = activate && combination.IsHitTestVisible;
            combination.Show();
            if (combination.WindowState == WindowState.Minimized) combination.WindowState = WindowState.Normal;
            if (activate && combination.IsHitTestVisible) combination.Activate();
            NotifyDesktopVisibility();
        }
        internal void CombinationClosed(CombinationWindow value)
        { if (ReferenceEquals(combination, value)) { combination = null; combinationHidden = false; NotifyDesktopVisibility(); } }
        void CloseCombinationForExit()
        {
            if (combination == null) return;
            bool before = Exiting; Exiting = true;
            try { combination.Close(); } finally { Exiting = before; }
        }
    }
}
