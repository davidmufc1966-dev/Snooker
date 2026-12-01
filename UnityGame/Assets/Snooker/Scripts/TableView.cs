using System.Collections.Generic;
using SnookerPhysics;
using UnityEngine;
using UnityEngine.Rendering;

namespace SnookerUnity
{
    /// <summary>
    /// Builds the table and the balls out of simple shapes (boxes, discs and spheres) and
    /// moves the balls to wherever the physics says they are.
    ///
    /// Sizes are real: one Unity unit is one metre.
    /// Directions: "up the table" (towards the black) is Unity's forward (+Z), and the
    /// player's right-hand side is Unity's right (+X).
    /// </summary>
    public sealed class TableView
    {
        public const float BallRadius = (float)BallPhysics.Radius;

        private const float CushionWidth = 0.05f;
        private const float CushionHeight = 0.04f;
        private const float RailWidth = 0.11f;
        private const float RailHeight = 0.045f;

        private readonly Transform _root;
        private readonly Transform[] _balls = new Transform[Rack.BallCount];

        public TableView(Table table)
        {
            _root = new GameObject("Snooker Table").transform;
            BuildTable(table);
            BuildBalls();
        }

        /// <summary>Converts a position from the physics (metres along and across the table) to a point in the Unity scene.</summary>
        public static Vector3 ToScene(Vec2 position, float height = BallRadius)
        {
            return new Vector3((float)position.Z, height, (float)position.X);
        }

        /// <summary>Converts an aim angle from the physics into a direction in the Unity scene.</summary>
        public static Vector3 DirectionInScene(double aimAngleRadians)
        {
            return new Vector3((float)System.Math.Sin(aimAngleRadians), 0f, (float)System.Math.Cos(aimAngleRadians));
        }

        /// <summary>Puts every ball where the physics says it is. Potted balls are hidden.</summary>
        public void ShowBalls(IReadOnlyList<BallState> balls)
        {
            for (int i = 0; i < _balls.Length && i < balls.Count; i++)
            {
                bool onTable = balls[i].Motion != MotionState.Potted;
                if (_balls[i].gameObject.activeSelf != onTable) _balls[i].gameObject.SetActive(onTable);
                if (onTable) _balls[i].position = ToScene(balls[i].Position);
            }
        }

        // ---- Building the table ----

        private void BuildTable(Table table)
        {
            float length = (float)table.Length;
            float width = (float)table.Width;
            float halfLength = length / 2f, halfWidth = width / 2f;
            float cornerGap = (float)table.CornerPocketReach;
            float middleGap = (float)table.MiddlePocketReach + BallRadius;
            float surround = CushionWidth + RailWidth;

            Material cloth = MakeMaterial(new Color(0.07f, 0.30f, 0.17f), 0.05f);
            Material cushion = MakeMaterial(new Color(0.05f, 0.23f, 0.13f), 0.05f);
            Material wood = MakeMaterial(new Color(0.20f, 0.10f, 0.05f), 0.45f);
            Material hole = MakeMaterial(new Color(0.02f, 0.02f, 0.02f), 0.0f);
            Material marking = MakeMaterial(new Color(0.85f, 0.90f, 0.85f), 0.0f);

            // The bed of the table. Its top surface is at height zero.
            Box("Cloth", new Vector3(0f, -0.02f, 0f), new Vector3(width + 2f * surround, 0.04f, length + 2f * surround), cloth);

            // Wooden rails round the outside.
            float railCentre = CushionWidth + RailWidth / 2f;
            Box("Rail top", new Vector3(0f, RailHeight / 2f, halfLength + railCentre), new Vector3(width + 2f * surround, RailHeight, RailWidth), wood);
            Box("Rail bottom", new Vector3(0f, RailHeight / 2f, -halfLength - railCentre), new Vector3(width + 2f * surround, RailHeight, RailWidth), wood);
            Box("Rail right", new Vector3(halfWidth + railCentre, RailHeight / 2f, 0f), new Vector3(RailWidth, RailHeight, length + 2f * CushionWidth), wood);
            Box("Rail left", new Vector3(-halfWidth - railCentre, RailHeight / 2f, 0f), new Vector3(RailWidth, RailHeight, length + 2f * CushionWidth), wood);

            // Cushions, with gaps where the pockets are.
            float endCushionLength = width - 2f * cornerGap;
            Box("Cushion top", new Vector3(0f, CushionHeight / 2f, halfLength + CushionWidth / 2f), new Vector3(endCushionLength, CushionHeight, CushionWidth), cushion);
            Box("Cushion bottom", new Vector3(0f, CushionHeight / 2f, -halfLength - CushionWidth / 2f), new Vector3(endCushionLength, CushionHeight, CushionWidth), cushion);

            float sideCushionLength = halfLength - cornerGap - middleGap;
            float sideCushionCentre = middleGap + sideCushionLength / 2f;
            foreach (float side in new[] { 1f, -1f })
            {
                foreach (float end in new[] { 1f, -1f })
                {
                    Box("Cushion side",
                        new Vector3(side * (halfWidth + CushionWidth / 2f), CushionHeight / 2f, end * sideCushionCentre),
                        new Vector3(CushionWidth, CushionHeight, sideCushionLength), cushion);
                }
            }

            // Pockets: dark holes behind the gaps.
            foreach (float side in new[] { 1f, -1f })
            {
                Disc("Middle pocket", new Vector3(side * (halfWidth + 0.035f), 0.0f, 0f), 0.052f, 0.004f, hole);
                foreach (float end in new[] { 1f, -1f })
                    Disc("Corner pocket", new Vector3(side * (halfWidth + 0.015f), 0.0f, end * (halfLength + 0.015f)), 0.062f, 0.004f, hole);
            }

            // The baulk line, the D and the six spots.
            float baulkLine = -halfLength + (float)Rack.BaulkLineDistance;
            Box("Baulk line", new Vector3(0f, 0.0002f, baulkLine), new Vector3(width, 0.0006f, 0.004f), marking);

            const int segments = 40;
            float dRadius = (float)Rack.DRadius;
            for (int i = 0; i < segments; i++)
            {
                // Short straight pieces laid end to end round the half-circle behind the baulk line.
                float a0 = Mathf.PI * i / segments, a1 = Mathf.PI * (i + 1) / segments;
                var p0 = new Vector3(dRadius * Mathf.Cos(a0), 0.0002f, baulkLine - dRadius * Mathf.Sin(a0));
                var p1 = new Vector3(dRadius * Mathf.Cos(a1), 0.0002f, baulkLine - dRadius * Mathf.Sin(a1));
                GameObject piece = Box("D", (p0 + p1) / 2f, new Vector3(0.004f, 0.0006f, (p1 - p0).magnitude + 0.001f), marking);
                piece.transform.rotation = Quaternion.LookRotation(p1 - p0, Vector3.up);
            }

            BallState[] spots = Rack.Standard(table);
            for (int colour = Rack.Yellow; colour <= Rack.Black; colour++)
                Disc("Spot", ToScene(spots[colour].Position, 0.0002f), 0.006f, 0.0006f, marking);
        }

        private void BuildBalls()
        {
            for (int i = 0; i < _balls.Length; i++)
            {
                GameObject ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                ball.name = Rack.Name(i);
                RemoveCollider(ball);
                ball.transform.SetParent(_root, false);
                ball.transform.localScale = Vector3.one * (2f * BallRadius);
                ball.GetComponent<Renderer>().sharedMaterial = MakeMaterial(BallColour(i), 0.9f);
                _balls[i] = ball.transform;
            }
        }

        private static Color BallColour(int ball)
        {
            switch (ball)
            {
                case Rack.CueBall: return new Color(0.96f, 0.94f, 0.88f);
                case Rack.Yellow: return new Color(0.92f, 0.78f, 0.10f);
                case Rack.Green: return new Color(0.03f, 0.36f, 0.20f);
                case Rack.Brown: return new Color(0.42f, 0.24f, 0.10f);
                case Rack.Blue: return new Color(0.10f, 0.28f, 0.72f);
                case Rack.Pink: return new Color(0.93f, 0.55f, 0.66f);
                case Rack.Black: return new Color(0.04f, 0.04f, 0.04f);
                default: return new Color(0.70f, 0.07f, 0.10f);
            }
        }

        // ---- Small building blocks ----

        private GameObject Box(string name, Vector3 centre, Vector3 size, Material material)
        {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            RemoveCollider(box);
            box.transform.SetParent(_root, false);
            box.transform.position = centre;
            box.transform.localScale = size;
            box.GetComponent<Renderer>().sharedMaterial = material;
            return box;
        }

        private void Disc(string name, Vector3 centre, float radius, float thickness, Material material)
        {
            GameObject disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            disc.name = name;
            RemoveCollider(disc);
            disc.transform.SetParent(_root, false);
            disc.transform.position = centre;
            // Unity's cylinder is 1 wide and 2 tall before scaling.
            disc.transform.localScale = new Vector3(2f * radius, thickness / 2f, 2f * radius);
            disc.GetComponent<Renderer>().sharedMaterial = material;
        }

        // The game does its own physics, so Unity's built-in collision shapes are not wanted.
        private static void RemoveCollider(GameObject shape)
        {
            Collider collider = shape.GetComponent<Collider>();
            if (collider != null) Object.Destroy(collider);
        }

        /// <summary>
        /// Makes a plain coloured material that works whichever of Unity's rendering
        /// set-ups the project uses (the older "Built-in" one or the newer "Universal" one).
        /// </summary>
        public static Material MakeMaterial(Color colour, float shine)
        {
            Material material = null;

            RenderPipelineAsset pipeline = GraphicsSettings.currentRenderPipeline;
            if (pipeline != null && pipeline.defaultMaterial != null)
                material = new Material(pipeline.defaultMaterial);

            if (material == null)
            {
                Shader shader = Shader.Find("Standard");
                if (shader == null) shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null) shader = Shader.Find("Sprites/Default");
                material = new Material(shader);
            }

            material.color = colour;
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", colour);
            if (material.HasProperty("_Glossiness")) material.SetFloat("_Glossiness", shine);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", shine);
            return material;
        }
    }
}
