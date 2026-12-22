using System;
using RpgEmpire.Domain.Quests;
using RpgEmpire.Domain.Session;
using RpgEmpire.Runtime.UI.Hud;

namespace RpgEmpire.Runtime.App.Adapters
{
    /// <summary>Montre la partie dans le HUD : vie, arme, zone, butin et quêtes. Un adaptateur par partie.</summary>
    public sealed class HudAdapter : IDisposable
    {
        private readonly PlayerStatusPresenter _status;
        private readonly ZoneBannerPresenter _zone;
        private readonly NotificationPresenter _notifications;
        private readonly GameSession _session;

        public HudAdapter(
            PlayerStatusPresenter status,
            ZoneBannerPresenter zone,
            NotificationPresenter notifications,
            GameSession session)
        {
            _status = status ?? throw new ArgumentNullException(nameof(status));
            _zone = zone ?? throw new ArgumentNullException(nameof(zone));
            _notifications = notifications ?? throw new ArgumentNullException(nameof(notifications));
            _session = session ?? throw new ArgumentNullException(nameof(session));
            _zone.Clear();
            _notifications.Clear();
            _session.MonsterLooted += OnMonsterLooted;
            _session.QuestChanged += OnQuestChanged;
        }

        /// <summary>À appeler à chaque frame, même en pause : une potion se boit dans l'inventaire.</summary>
        public void Refresh()
        {
            _status.SetHealth(_session.Health.Current, _session.Health.Max);
            _status.SetWeapon(_session.Combat.Set.Primary.Id);
            _zone.SetZone(_session.ZoneName);
        }

        /// <summary>Annonce un objet ramassé. Achats et récompenses de quête n'ont pas à passer par ici.</summary>
        public void NotifyLoot(string itemId, int quantity) =>
            _notifications.NotifyLoot(_session.Inventory.Catalog.Get(itemId).Name, quantity);

        public void Dispose()
        {
            _session.MonsterLooted -= OnMonsterLooted;
            _session.QuestChanged -= OnQuestChanged;
        }

        private void OnMonsterLooted(MonsterLooted looted)
        {
            foreach (var drop in looted.Drops)
            {
                NotifyLoot(drop.ItemId, drop.Quantity);
            }
        }

        private void OnQuestChanged(QuestTransition transition)
        {
            switch (transition.Kind)
            {
                case QuestTransitionKind.Accepted:
                    _notifications.NotifyQuest(QuestNotice.Accepted, transition.Quest.Title);
                    break;
                case QuestTransitionKind.BecameReady:
                    _notifications.NotifyQuest(QuestNotice.ReadyToTurnIn, transition.Quest.Title);
                    break;
                case QuestTransitionKind.TurnedIn:
                    _notifications.NotifyQuest(QuestNotice.TurnedIn, transition.Quest.Title);
                    break;
            }
        }
    }
}
