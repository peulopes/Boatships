using UnityEngine;
using UnityEngine.SceneManagement;

namespace Boatships
{
    /// <summary>Installs the world-map voyage layer (character, travel controller, map UI, character creation)
    /// into any campaign scene when it loads, so existing scenes need no rebuild.
    /// Scenes without a BoatshipsSaveCoordinator (the milestone prototypes) are left untouched.</summary>
    public static class BoatshipsVoyageBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Register()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (Object.FindAnyObjectByType<BoatshipsTravelController>() != null) return;
            BoatshipsSaveCoordinator saves = Object.FindAnyObjectByType<BoatshipsSaveCoordinator>();
            if (saves == null) return;
            Install(saves);
        }

        public static void Install(BoatshipsSaveCoordinator saves)
        {
            PortEconomy economy = Object.FindAnyObjectByType<PortEconomy>();
            PortDocking docking = Object.FindAnyObjectByType<PortDocking>();
            BoatshipsEncounterDirector director = Object.FindAnyObjectByType<BoatshipsEncounterDirector>();
            BoatshipsCrewProgression progression = Object.FindAnyObjectByType<BoatshipsCrewProgression>();
            BoatshipsCampaignHUD hud = Object.FindAnyObjectByType<BoatshipsCampaignHUD>();
            OceanWaves ocean = Object.FindAnyObjectByType<OceanWaves>();
            BoatshipsMobilePresentation presentation = Object.FindAnyObjectByType<BoatshipsMobilePresentation>();
            if (economy == null || docking == null || director == null || director.World == null || progression == null)
            {
                Debug.LogWarning("Boatships voyage layer not installed: the campaign scene is missing core systems.");
                return;
            }
            GameObject flagship = progression.gameObject;
            director.AutoWaves = false;
            if (presentation != null) BoatshipsUI.ClickSound = presentation.Click;

            GameObject host = new GameObject("Boatships Voyage");
            BoatshipsCharacter character = host.AddComponent<BoatshipsCharacter>();
            character.Configure(director.World, economy, saves, flagship.transform);
            BoatshipsTravelController travel = host.AddComponent<BoatshipsTravelController>();
            travel.Configure(director.World, economy, docking, director, saves, character, hud, flagship.transform,
                flagship.GetComponent<ShipArcadeController>(), flagship.GetComponent<WeaponGroupCombat>(),
                flagship.GetComponent<ShipFlooding>(), ocean);
            BoatshipsWorldMapView view = host.AddComponent<BoatshipsWorldMapView>();
            view.Configure(travel, director.World, hud);
            // Fog of war on the globe: what the flagship has seen stays charted.
            BoatshipsCharts charts = host.AddComponent<BoatshipsCharts>();
            charts.Configure(travel, director.World);
            view.BindCharts(charts);
            // The harbour services screen offers the way back ashore, to the building the player came aboard from.
            travel.BindPortServices(Object.FindAnyObjectByType<PortDemoUI>());
            // Hides islands streaming in around the destination when leaving the map for a local place.
            host.AddComponent<BoatshipsTransitionCurtain>().Configure(travel, director.World);
            BoatshipsCharacterCreation creation = host.AddComponent<BoatshipsCharacterCreation>();
            if (hud != null) hud.BindVoyage(character, creation);

            // First-person layer: port towns, battles aboard AI ships, and boarding actions.
            BoatshipsFirstPerson firstPerson = host.AddComponent<BoatshipsFirstPerson>();
            firstPerson.Configure(view, hud, docking, presentation != null ? presentation.Canvas : null, character);
            BoatshipsTown town = host.AddComponent<BoatshipsTown>();
            BoatshipsCrewBattle crewBattle = host.AddComponent<BoatshipsCrewBattle>();
            crewBattle.Configure(director, firstPerson, character, ocean);
            travel.BindFirstPerson(firstPerson, town, crewBattle);
            // Buildings you can walk into (the tavern), each built in its own scene for the visit.
            BoatshipsInteriors interiors = host.AddComponent<BoatshipsInteriors>();
            interiors.Configure(travel);
            travel.BindInteriors(interiors);
            BoatshipsInventory inventory = host.AddComponent<BoatshipsInventory>();
            inventory.Configure(director.World, economy, character, travel, view, firstPerson, flagship.transform);
            travel.BindInventory(inventory);
            BoatshipsConquest conquest = host.AddComponent<BoatshipsConquest>();
            conquest.Configure(director.World, economy, character, travel, view, firstPerson,
                Object.FindAnyObjectByType<BoatshipsCrewManager>(), flagship.transform);
            travel.BindConquest(conquest);
            // Renown and clan tiers, sea lords, port requests, treasure charts, a kingdom of your own.
            BoatshipsRealm realm = host.AddComponent<BoatshipsRealm>();
            realm.Configure(director.World, economy, character, travel, conquest, firstPerson);
            BoatshipsShipBattle shipBattle = host.AddComponent<BoatshipsShipBattle>();
            shipBattle.Configure(firstPerson, director, economy, character, Object.FindAnyObjectByType<BoatshipsCrewManager>(), ocean, travel);
            travel.BindShipBattle(shipBattle);
            // The continent's shipwrights build their region's vessel class for the flagship.
            BoatshipsShipCommissions commissions = host.AddComponent<BoatshipsShipCommissions>();
            commissions.Configure(travel, economy, flagship.transform);
            // Coastal exploring in first person: sail in at the wheel, row ashore and walk the island.
            // Ashore: driftwood, forage, flotsam, castaways, shrines, pirate caches and charted treasure.
            BoatshipsShoreFinds shoreFinds = host.AddComponent<BoatshipsShoreFinds>();
            shoreFinds.Configure(director.World, economy, inventory, realm, travel, firstPerson);
            BoatshipsIslandExpedition expedition = host.AddComponent<BoatshipsIslandExpedition>();
            expedition.Configure(firstPerson, travel, shoreFinds);
            travel.BindIslandExpedition(expedition);
            BoatshipsBoarding boarding = Object.FindAnyObjectByType<BoatshipsBoarding>();
            // Own-ship battles are fought on deck (BoatshipsShipBattle: the wheel, hand-loaded guns, full NPC crews);
            // a boarding from the sky view crosses over in first person.
            if (boarding != null)
                host.AddComponent<BoatshipsBoardingFirstPerson>().Configure(boarding, firstPerson, travel, flagship.transform);

            // Wherever the ship is refitted (the harbour, the campaign HUD, the shipwright), she is shown in a dry dock
            // with shipwrights at work round her, under a garage screen of parts, prices and stats.
            ShipCustomization shipyard = flagship.GetComponent<ShipCustomization>();
            VoxelHull hull = flagship.GetComponentInChildren<VoxelHull>();
            if (shipyard != null && hull != null)
                host.AddComponent<BoatshipsDryDock>().Configure(new DryDockServices
                {
                    Economy = economy, Docking = docking, Shipyard = shipyard, Hull = hull,
                    Flooding = flagship.GetComponent<ShipFlooding>(), Movement = flagship.GetComponent<ShipArcadeController>(),
                    Weapons = flagship.GetComponent<WeaponGroupCombat>(), Journal = Object.FindAnyObjectByType<BoatshipsCampaignJournal>(),
                    Inventory = inventory, Character = character, Travel = travel, Commissions = commissions
                }, hud, view, presentation != null ? presentation.Canvas : null);

            // PC sailing HUD: ship status card and the crew drawer (P).
            BoatshipsSailingHud sailing = host.AddComponent<BoatshipsSailingHud>();
            sailing.Configure(presentation, hud, travel, docking, economy, flagship);
            view.BindSailingHud(sailing);
        }
    }
}
