using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DeliveryLife
{
    /// <summary>Full-screen city map (minimap RenderTexture) + districts.</summary>
    public class CityMapScreen : ScreenPanel
    {
        public Text titleText;
        public RawImage mapImage;
        public Text playerPositionText;
        public Text objectiveText;
        public Transform listRoot;
        public GameObject rowPrefab;
        public Text emptyText;
        public List<DistrictConfig> districtConfigs = new List<DistrictConfig>();

        private float _timer;

        public override void Refresh()
        {
            SetText(titleText, "City Map");
            RefreshObjective();
            RefreshPosition();
            UiList.Clear(listRoot);

            EconomyService economy = Economy;
            SaveData data = Data;
            int rows = 0;
            if (districtConfigs != null)
            {
                for (int i = 0; i < districtConfigs.Count; i++)
                {
                    DistrictConfig district = districtConfigs[i];
                    if (district == null) continue;
                    bool unlocked = economy != null
                        ? economy.OwnsDistrict(district)
                        : data != null && data.unlockedDistricts.Contains(district.districtId);
                    DistrictConfig captured = district;
                    UiList.AddRow(rowPrefab, listRoot,
                        district.displayName,
                        unlocked
                            ? "Unlocked"
                            : "Requires level " + district.requiredLevel,
                        unlocked ? "Open" : Money(district.unlockCost),
                        unlocked ? "View" : "Unlock",
                        delegate { OnDistrictRowClicked(captured); });
                    rows++;
                }
            }
            if (emptyText != null)
            {
                emptyText.gameObject.SetActive(rows == 0);
                SetText(emptyText, "No districts configured");
            }
        }

        private void Update()
        {
            if (!IsVisible) return;
            _timer += Time.unscaledDeltaTime;
            if (_timer < 0.25f) return;
            _timer = 0f;
            RefreshPosition();
            RefreshObjective();
        }

        private void RefreshPosition()
        {
            Transform player = Bootstrap != null && Bootstrap.vehicle != null
                ? Bootstrap.vehicle.transform
                : null;
            SetText(playerPositionText, player != null
                ? "You are at (" + Mathf.RoundToInt(player.position.x) + ", " +
                  Mathf.RoundToInt(player.position.z) + ")"
                : string.Empty);
        }

        private void RefreshObjective()
        {
            OrderManager orders = Orders;
            Order current = orders != null ? orders.Current : null;
            if (current == null || !current.IsActive)
            {
                SetText(objectiveText, "No active delivery");
                return;
            }
            SetText(objectiveText, (current.IsPickupPhase
                ? "Pickup: " + current.restaurantName
                : "Deliver: " + current.customerName) +
                " - " + FormatDistance(orders.DistanceToTarget));
        }

        private void OnDistrictRowClicked(DistrictConfig district)
        {
            Click();
            EconomyService economy = Economy;
            if (economy != null && economy.OwnsDistrict(district))
            {
                Notify(district.displayName + " is unlocked - ride in and explore!");
                return;
            }
            DistrictUnlockScreen.PendingDistrict = district;
            Go(ScreenId.DistrictUnlock);
        }

        public void OnCloseClicked() { Click(); GoBack(); }
    }
}
