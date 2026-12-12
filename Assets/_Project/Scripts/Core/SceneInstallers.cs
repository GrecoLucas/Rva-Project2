using ArcaneRestoration.Intro;
using ArcaneRestoration.Magic;
using ArcaneRestoration.People;
using ArcaneRestoration.World;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ArcaneRestoration.Core
{
    /// <summary>
    /// The parts of the city that are built by code install themselves with RuntimeInitializeOnLoadMethod, which only
    /// runs once per launch. This installs them again when Restart or Menu reloads the scene.
    /// </summary>
    static class SceneInstallers
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Register()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            TaxiIntro.Install();
            ParkStreetLayout.Arrange();
            DesktopLocomotion.Install();
            SimulatorInputGuard.Install();
            ControllerPointerVisibility.Install();
            PlazaGround.Install();
            ParkMeadow.EnsureInScene();
            CityGraffiti.Install();
            CityRain.Install();
            CityDusk.Install();
            CityBus.Install();
            HolidayDecorations.Install();
            ParkChildren.Install();
            PetManager.EnsureInScene();
            RatManager.EnsureInScene();
            TrashBirdManager.EnsureInScene();
            CockroachManager.EnsureInScene();
        }
    }
}
