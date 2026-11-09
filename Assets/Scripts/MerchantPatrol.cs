using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace TreasureRoutes
{
    public partial class Ship
    {
        public bool CargoPatrolInitialized { get; internal set; }
        public Vector2Int CargoPatrolCenter { get; internal set; }
        public RectInt CargoPatrolBounds { get; internal set; }
        public bool CargoEscaping { get; internal set; }
        public Vector2Int CargoEscapeExit { get; internal set; }
        internal int cargoPatrolNextCorner;
        internal bool cargoEscapeRoutePlanned;
    }

    public partial class Battle
    {
        // Called by the normal cargo branch of Decide. Initialization is delayed
        // until that first decision, after a challenge has placed its formation.
        void DecideCargo(int index)
        {
            var cargo = ships[index];
            if (!cargo.Fighting) return;
            if (!cargo.CargoPatrolInitialized)
            {
                cargo.CargoPatrolInitialized = true;
                cargo.CargoPatrolCenter = Vector2Int.RoundToInt(cargo.Center);
                int x = Mathf.Clamp(cargo.CargoPatrolCenter.x, 7, Width - 8);
                int y = Mathf.Clamp(cargo.CargoPatrolCenter.y, 6, Height - 7);
                cargo.CargoPatrolBounds = new RectInt(x - 6, y - 5, 13, 11);
                cargo.cargoPatrolNextCorner = (cargo.heading + 2) % 4;
                var merchants = ships.Where(ship => ship.enemy == cargo.enemy && ship.data.type == 4).ToList();
                bool northExit = ChallengeVariant > 0 && merchants.Count > 1 && merchants.IndexOf(cargo) == 0;
                cargo.CargoEscapeExit = new Vector2Int(Width - 2, northExit ? 3 : Height - 4);
                // First encounters retain their established route and waypoint
                // offset. Rematches use two short, separated departure lanes.
                if (ChallengeVariant > 0) cargo.cargoWaypoint = 0;
            }
            if (cargo.WaitingForPassage) RequestCargoRightOfWay(index);

            if (RetreatUnlocked)
            {
                if (!cargo.CargoEscaping)
                {
                    cargo.CargoEscaping = true;
                    // Stop completes the reserved cell and straightens a bent
                    // hull. Never snap position or change heading at the deadline.
                    cargo.Stop();
                }
                if (cargo.Turning)
                {
                    if (!cargo.moving && cargo.path.Count == 0) { RequestCargoRightOfWay(index); cargo.Stop(); }
                    cargo.status = "完成转向 · 随后撤离";
                    return;
                }
                if (cargo.moving)
                {
                    cargo.status = cargo.cargoEscapeRoutePlanned ? CargoDepartureStatus(cargo) : "驶离巡航区 · 准备撤离";
                    return;
                }
                if (cargo.path.Count == 0) PlanCargoEscape(index);
                if (!cargo.escaped) cargo.status = cargo.WaitingForPassage ? "出口航路拥堵 · 等待让航"
                    : cargo.cargoEscapeRoutePlanned ? CargoDepartureStatus(cargo) : "出口航路受阻 · 正在调整";
                return;
            }

            if (cargo.Turning && !cargo.moving && cargo.path.Count == 0)
            {
                RequestCargoRightOfWay(index);
                cargo.Stop();
                cargo.status = "避让护卫 · 完成转向";
                return;
            }
            if (cargo.moving || cargo.path.Count > 0)
            {
                cargo.status = cargo.WaitingForPassage ? "巡航航道拥堵 · 等待让航" : "护航区巡航 · 3:00后撤离";
                return;
            }
            PlanCargoPatrol(index);
        }

        void RequestCargoRightOfWay(int index)
        {
            var cargo = ships[index];
            Vector2Int blockedCell = cargo.cells[0] + Rules.Dirs[cargo.heading];
            foreach (int guardIndex in cargo.guards)
            {
                if (guardIndex < 0 || guardIndex >= ships.Count || guardIndex == index) continue;
                var guard = ships[guardIndex];
                // Only the merchant's own NPC escort can be asked to give way.
                // Player orders and unrelated ships are never commandeered.
                if (!guard.enemy || guard.enemy != cargo.enemy || !guard.Fighting || guard.data.type == 4
                    || !(guard.cells.Contains(blockedCell) || (guard.moving && guard.nextCells.Contains(blockedCell)))) continue;
                if (guard.moving || (guard.path.Count > 0 && !guard.WaitingForPassage))
                {
                    guard.aiClock = Mathf.Max(guard.aiClock, 2f);
                    return;
                }
                for (int turn = 0; turn < 4; turn++)
                {
                    Vector2Int destination = guard.cells[0] + Rules.Dirs[(guard.heading + turn) % 4] * (guard.cells.Count + 2);
                    var route = FindPath(guardIndex, destination);
                    if (route == null || route.Count == 0) continue;
                    guard.SetNavigationGoal(destination, -1);
                    guard.path = new Queue<Vector2Int>(route); guard.stopping = false;
                    guard.aiClock = 2f; guard.status = "为货船让航";
                    // Keep its designated attack target; ordinary combat AI
                    // resumes after the temporary yielding manoeuvre.
                    return;
                }
            }
        }

        void PlanCargoPatrol(int index)
        {
            var cargo = ships[index];
            RectInt bounds = cargo.CargoPatrolBounds;
            int left = bounds.xMin, right = bounds.xMax - 1, top = bounds.yMin, bottom = bounds.yMax - 1;
            Vector2Int[] corners = { new Vector2Int(left, top), new Vector2Int(right, top),
                new Vector2Int(right, bottom), new Vector2Int(left, bottom) };
            // Clockwise arrivals: north at top-left, east at top-right, etc.
            int[] arrivalHeading = { 3, 0, 1, 2 };
            for (int pass = 0; pass < 2; pass++)
                for (int offset = 0; offset < 4; offset++)
                {
                    int corner = (cargo.cargoPatrolNextCorner + offset) % 4;
                    Vector2Int goal = corners[corner];
                    if (pass == 1)
                    {
                        // Occupied corner stations must not turn the merchant
                        // into a permanent target. Try an inset circuit as well.
                        goal += new Vector2Int(corner == 0 || corner == 3 ? 2 : -2, corner < 2 ? 2 : -2);
                    }
                    int heading = arrivalHeading[corner];
                    bool stationClear = true;
                    for (int part = 0; part < cargo.cells.Count; part++)
                    {
                        Vector2Int cell = goal - Rules.Dirs[heading] * part;
                        if (!bounds.Contains(cell) || Occupied(index, cell)) { stationClear = false; break; }
                    }
                    if (!stationClear) continue;
                    var path = FindPath(index, goal, heading);
                    if (path == null || path.Count == 0 || path.Any(cell => !bounds.Contains(cell))) continue;
                    cargo.SetNavigationGoal(goal, heading);
                    cargo.path = new Queue<Vector2Int>(path);
                    cargo.stopping = false; cargo.targetId = -1;
                    cargo.cargoPatrolNextCorner = (corner + 1) % 4;
                    cargo.status = pass == 0 && offset == 0 ? "护航区巡航 · 3:00后撤离" : "绕开护卫 · 继续巡航";
                    return;
                }
            // A moving escort can temporarily occupy every immediate lane.
            // Cycle the preferred station and retry on the normal AI cadence.
            cargo.cargoPatrolNextCorner = (cargo.cargoPatrolNextCorner + 1) % 4;
            cargo.status = "避让护卫 · 寻找巡航航路";
        }

        void PlanCargoEscape(int index)
        {
            var cargo = ships[index];
            Vector2Int[] waypoints = ChallengeVariant > 0
                ? new[] { new Vector2Int(Width - 5, cargo.CargoEscapeExit.y), cargo.CargoEscapeExit }
                : new[] { new Vector2Int(43, 3), new Vector2Int(Width - 5, 3),
                    new Vector2Int(Width - 5, Height - 4), new Vector2Int(Width - 2, Height - 4) };
            if (cargo.cargoWaypoint < waypoints.Length
                && Vector2Int.Distance(cargo.cells[0], waypoints[cargo.cargoWaypoint]) <= 1) cargo.cargoWaypoint++;
            if (cargo.cargoWaypoint >= waypoints.Length)
            {
                cargo.escaped = true;
                cargo.status = "已驶离战场";
                message = "货船驶离战场，载金未被夺取。";
                return;
            }
            cargo.cargoEscapeRoutePlanned = Navigate(index, waypoints[cargo.cargoWaypoint]);
        }

        string CargoDepartureStatus(Ship cargo)
        {
            return ChallengeVariant == 0 ? "驶向东侧出口"
                : cargo.CargoEscapeExit.y < Height / 2 ? "分路突围 · 东北出口" : "侧翼突围 · 东南出口";
        }
    }
}
