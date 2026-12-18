using Godot;
using System;

[Tool]
[GlobalClass]
public partial class HeadHideModifier : SkeletonModifier3D
{
	public override void _ProcessModification()
		{
			Skeleton3D skeleton = GetSkeleton();
			if (skeleton == null) return;

			int headBoneIndex = skeleton.FindBone("Head");
			if (headBoneIndex != -1)
			{
				skeleton.SetBonePoseScale(headBoneIndex, Vector3.Zero);
			}
		}
}
