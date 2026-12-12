using UnityEngine;

namespace DeliveryLife
{
    /// <summary>
    /// Headquarters facade over EconomyService (hire / upgrade / passive
    /// income) plus the drone dispatch simulation: owning the Drone lets the
    /// player send it on a 60s autonomous job for +$150, draining battery
    /// that recharges while idle.
    /// </summary>
    public class BusinessService : MonoBehaviour
    {
        public EconomyService economy;

        public float droneJobSeconds = 60f;
        public int droneJobPayout = 150;
        public float droneBatteryCost = 25f;
        public float droneRechargePerSecond = 0.5f;

        public bool DroneBusy { get; private set; }
        public float DroneTimeRemaining { get; private set; }
        public float DroneBattery { get; private set; }

        public bool OwnsDrone
        {
            get
            {
                EconomyService resolved = ResolveEconomy();
                return resolved != null && resolved.OwnsVehicle(VehicleType.Drone);
            }
        }

        public bool DroneReady
        {
            get { return OwnsDrone && !DroneBusy && DroneBattery >= droneBatteryCost; }
        }

        private void Awake()
        {
            DroneBattery = 100f;
            ResolveEconomy();
        }

        private EconomyService ResolveEconomy()
        {
            if (economy == null) economy = EconomyService.Instance;
            return economy;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            if (DroneBusy)
            {
                DroneTimeRemaining -= dt;
                if (DroneTimeRemaining <= 0f)
                {
                    DroneBusy = false;
                    DroneTimeRemaining = 0f;
                    EconomyService resolved = ResolveEconomy();
                    if (resolved != null)
                    {
                        resolved.AddCash(droneJobPayout);
                        if (resolved.save != null) resolved.save.Save();
                    }
                    GameEvents.RaiseNotification(
                        "Drone delivery complete: +$" + droneJobPayout);
                }
            }
            else if (DroneBattery < 100f)
            {
                DroneBattery = Mathf.Min(
                    100f, DroneBattery + droneRechargePerSecond * dt);
            }
        }

        public bool TryDispatchDrone()
        {
            EconomyService resolved = ResolveEconomy();
            if (resolved == null || !resolved.OwnsVehicle(VehicleType.Drone))
            {
                GameEvents.RaiseNotification("You need to own the Drone first");
                return false;
            }
            if (DroneBusy)
            {
                GameEvents.RaiseNotification("Drone is already on a delivery");
                return false;
            }
            if (DroneBattery < droneBatteryCost)
            {
                GameEvents.RaiseNotification("Drone battery too low - let it recharge");
                return false;
            }
            DroneBattery -= droneBatteryCost;
            DroneBusy = true;
            DroneTimeRemaining = droneJobSeconds;
            GameEvents.RaiseNotification("Drone dispatched!");
            return true;
        }

        // ------------------------------------------------- economy passthrough

        public bool TryHireEmployee()
        {
            EconomyService resolved = ResolveEconomy();
            return resolved != null && resolved.TryHireEmployee();
        }

        public bool TryUpgradeBusiness()
        {
            EconomyService resolved = ResolveEconomy();
            return resolved != null && resolved.TryUpgradeBusiness();
        }

        public int CollectPassiveIncome()
        {
            EconomyService resolved = ResolveEconomy();
            return resolved != null ? resolved.CollectPassiveIncome() : 0;
        }

        // ------------------------------------------------------ button handlers
        // Void no-arg wrappers so the builder can wire authored UI buttons
        // with persistent listeners.

        public void OnHireEmployeeClicked()
        {
            TryHireEmployee();
        }

        public void OnUpgradeBusinessClicked()
        {
            TryUpgradeBusiness();
        }

        public void OnCollectPassiveClicked()
        {
            int amount = CollectPassiveIncome();
            if (amount <= 0)
                GameEvents.RaiseNotification("No passive income to collect yet");
        }

        public void OnDispatchDroneClicked()
        {
            TryDispatchDrone();
        }
    }
}
