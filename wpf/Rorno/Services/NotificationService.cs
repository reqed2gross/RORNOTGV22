using System.Collections.ObjectModel;
using System.Linq;
using Rorno.Models;

namespace Rorno.Services
{
    public class NotificationService
    {
        private const int MaxEntries = 50;

        public ObservableCollection<AppNotification> Items { get; private set; }
        public bool NotifyDownloads { get; set; }
        public bool NotifySystem { get; set; }
        public bool NotifyErrors { get; set; }

        public NotificationService()
        {
            Items = new ObservableCollection<AppNotification>();
            NotifyDownloads = true;
            NotifySystem = true;
            NotifyErrors = true;
        }

        public int UnreadCount
        {
            get { return Items.Count(n => !n.IsRead); }
        }

        public void Push(NotificationKind kind, string title, string message)
        {
            if (kind == NotificationKind.Download && !NotifyDownloads)
            {
                return;
            }
            if (kind == NotificationKind.System && !NotifySystem)
            {
                return;
            }
            if (kind == NotificationKind.Error && !NotifyErrors)
            {
                return;
            }

            Items.Insert(0, new AppNotification(kind, title, message));
            while (Items.Count > MaxEntries)
            {
                Items.RemoveAt(Items.Count - 1);
            }
        }

        public void MarkAllRead()
        {
            foreach (AppNotification item in Items)
            {
                item.IsRead = true;
            }
        }

        public void Clear()
        {
            Items.Clear();
        }
    }
}
