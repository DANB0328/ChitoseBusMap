using System.Linq;
using ChitoseMap;
using UnityEngine;

namespace ChitoseShifts
{
    // Fictional teaching targets near recognizable map locations. No measured demand or population.
    public static class AccessEvaluation
    {
        static readonly Vector2[] points={MapView.Project(42.828,141.651),MapView.Project(42.838,141.648),MapView.Project(42.843,141.645),MapView.Project(42.818,141.650),MapView.Project(42.804,141.668),MapView.Project(42.845,141.672)};
        static readonly int[] regions={0,0,1,2,2,3};
        public struct Result {public int facilities,newFacilities,regions;}
        static int[] Covered(RouteService service,BusRoute route)
        {
            var stops=route.points.Where(p=>p.IsStop).Select(p=>service.Document.stops.Find(s=>s.id==p.stopId)).Where(s=>s!=null).ToList();
            var hit=Enumerable.Range(0,points.Length).Where(i=>stops.Any(s=>Vector2.Distance(service.roads.Position(s.anchor),points[i])<=3)).ToArray();
            return hit.Length<2?new int[0]:hit;
        }
        public static Result Evaluate(RouteService service,BusRoute route)
        {
            var hit=Covered(service,route);var existing=service.Document.routes.Where(r=>r.id!=route.id).SelectMany(r=>Covered(service,r)).Distinct().ToArray();
            return new Result{facilities=hit.Length,newFacilities=hit.Except(existing).Count(),regions=hit.Select(i=>regions[i]).Distinct().Count()};
        }
    }
}
