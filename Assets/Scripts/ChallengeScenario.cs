using System.Linq;
using UnityEngine;

namespace TreasureRoutes
{
    public static class ChallengeScenario
    {
        // Applied after the shared campaign formation. The rematch changes
        // manoeuvring decisions, not ship statistics, treasure or clear quotas.
        public static void ApplyRematchDeployment(Battle battle)
        {
            if (battle == null || battle.ChallengeVariant == 0) return;
            Vector2Int[] guardStations = { new Vector2Int(64, 19), new Vector2Int(64, 45),
                new Vector2Int(71, 27), new Vector2Int(71, 37) };
            var guards = battle.ships.Where(ship => ship.enemy && ship.data.type != 4).ToArray();
            for (int index = 0; index < guards.Length; index++)
                Place(guards[index], guardStations[index % guardStations.Length]
                    + new Vector2Int(index / guardStations.Length * 10, 0), 2);
            var merchants = battle.ships.Where(ship => ship.enemy && ship.data.type == 4).ToArray();
            for (int index = 0; index < merchants.Length; index++)
            {
                Place(merchants[index], new Vector2Int(82, merchants.Length == 1 ? 49 : 15 + index * 34), 2);
                merchants[index].cargoWaypoint = 0;
            }
        }

        static void Place(Ship ship, Vector2Int head, int heading)
        {
            ship.heading = heading;
            ship.cells.Clear();
            for (int part = 0; part < ship.data.hp.Length; part++)
                ship.cells.Add(head - Rules.Dirs[heading] * part);
        }
    }
}
