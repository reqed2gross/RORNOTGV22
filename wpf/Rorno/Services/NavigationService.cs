using System;

namespace Rorno.Services
{
    public enum AppTab
    {
        TabHome,
        TabLiked,
        TabSaved,
        TabPinned,
        TabSettings,
        TabPersonalize
    }

    public class NavigationService
    {
        private AppTab _currentTab;

        public AppTab CurrentTab
        {
            get { return _currentTab; }
        }

        public event EventHandler<AppTab> TabChanged;

        public NavigationService()
        {
            _currentTab = AppTab.TabHome;
        }

        public void NavigateTo(AppTab tab)
        {
            if (_currentTab == tab)
            {
                return;
            }
            _currentTab = tab;
            EventHandler<AppTab> handler = TabChanged;
            if (handler != null)
            {
                handler(this, tab);
            }
        }
    }
}
