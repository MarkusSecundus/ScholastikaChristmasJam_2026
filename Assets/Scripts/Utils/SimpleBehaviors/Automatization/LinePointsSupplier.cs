using MarkusSecundus.Utils.Extensions;
using MarkusSecundus.Utils.Primitives;
using MarkusSecundus.Utils.Randomness;
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace MarkusSecundus.Utils.Behaviors.Automatization
{
	/// <summary>
	/// Provides points along a line segment. Modify the object's <see cref="Transform"/> to transform the line.
	/// </summary>
	public class LinePointsSupplier : IPointsSupplier
	{
		/// <summary>
		/// Color of the gizmo visualization. To be used from editor.
		/// </summary>
		public Color Color = Color.black;

		/// <summary>
		/// Whether the shape should be visualized in editor.
		/// </summary>
		public bool ShouldDrawTheGizmo = true;

		/// <summary>
		/// Local-space start point of the line.
		/// </summary>
		public Vector3 LocalStart = new Vector3(-0.5f, 0f, 0f);

		/// <summary>
		/// Local-space end point of the line.
		/// </summary>
		public Vector3 LocalEnd = new Vector3(0.5f, 0f, 0f);

		/// <summary>
		/// Normalized starting position along the line segment.
		/// </summary>
		[Range(0f, 1f)] public float MinT = 0f;

		/// <summary>
		/// Normalized ending position along the line segment.
		/// </summary>
		[Range(0f, 1f)] public float MaxT = 1f;

		/// <summary>
		/// How many subdivisions to split the line into (yields Segments + 1 points).
		/// </summary>
		[Min(1)] public int Segments = 8;

		[SerializeField] public bool TryToFitNavMesh = false;

		private void OnDrawGizmos()
		{
			if (!ShouldDrawTheGizmo) return;

			Gizmos.color = Color;

			Vector3 lastPoint = default;
			using var it = IteratePoints().GetEnumerator();
			if (it.MoveNext())
				lastPoint = it.Current;

			while (it.MoveNext())
			{
				Gizmos.DrawLine(lastPoint, it.Current);
				lastPoint = it.Current;
			}
		}

		/// <inheritdoc/>
		public override IEnumerable<Vector3> IteratePoints()
		{
			int count = Mathf.Max(1, Segments);
			for (int i = 0; i <= count; i++)
			{
				float t = Mathf.Lerp(MinT, MaxT, (float)i / count);
				yield return _navmeshFix(GetPointAt(t));
			}
		}

		/// <inheritdoc/>
		public override Vector3 GetRandomPoint(System.Random rand)
		{
			float t = rand.NextFloat(MinT, MaxT);
			return _navmeshFix(GetPointAt(t));
		}

		/// <inheritdoc/>
		public override Vector3 GetRandomPointInVolume(System.Random rand) => GetRandomPoint(rand);

		private Vector3 GetPointAt(float t)
		{
			var localPos = Vector3.LerpUnclamped(LocalStart, LocalEnd, t);
			return transform.LocalToGlobal(localPos);
		}

		private Vector3 _navmeshFix(Vector3 v)
		{
			if (TryToFitNavMesh && NavMesh.SamplePosition(v, out var hit, transform.lossyScale.MaxMember(), ~0))
				return hit.position;
			return v;
		}
	}
}