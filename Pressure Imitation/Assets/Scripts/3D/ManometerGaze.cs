namespace ThreeD
{
    using UnityEngine;

    public static class ManometerGaze
    {
        public static bool IsLookingAtDial(Camera camera, Transform dial)
        {
            if (camera == null || dial == null || !dial.gameObject.activeInHierarchy) return false;
            if (Vector3.Dot(dial.forward, camera.transform.position - dial.position) >= 0) return false;
            var ray = camera.ViewportPointToRay(new Vector3(.5f, .5f));
            var plane = new Plane(dial.forward, dial.position);
            if (!plane.Raycast(ray, out float distance) || distance <= 0 || distance > 15) return false;
            Vector3 local = dial.InverseTransformPoint(ray.GetPoint(distance));
            if (local.x * local.x + local.y * local.y > .25f) return false;
            // Допуск для толщины корпуса; посторонние предметы и удерживаемый ИКСУ скрывают подсказку.
            float clearance = Mathf.Max(.02f, dial.TransformVector(Vector3.forward * .2f).magnitude);
            if (Physics.Raycast(ray, out var hit, Mathf.Max(0, distance - clearance), ~0, QueryTriggerInteraction.Ignore))
                return hit.transform.IsChildOf(dial);
            return true;
        }
    }
}
