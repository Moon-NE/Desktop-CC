using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace MintUnityFull
{
    // The animation player continues evaluating Mint's authored poses, hand contacts
    // and gaze. The second skeleton receives their final rotations in hierarchy order.
    internal sealed class OriginalMintLook
    {
        struct Joint { public Transform source, target; public Quaternion alignment; }
        struct ChestAnchor { public Transform source,target; public Vector3 sourceRest,targetRest; }
        struct Shape { public int source, target; }
        struct Panel { public Transform root, thigh; public Quaternion rest, legRest; public float gain; }
        readonly Joint[] joints;
        readonly ChestAnchor[] chestAnchors;
        readonly Shape[] shapes;
        readonly Panel[] panels;
        readonly Transform sourceHips, targetHips, pelvis, driver;
        readonly GameObject look;
        readonly SkinnedMeshRenderer original, current;
        readonly Quaternion rootAlignment;
        readonly Vector3 hipOffset;
        static readonly string[] fitClips={"A3","M_00","M_27"};
        static readonly int[] fitFrames={12,78,166};
        readonly int[] fitShapes=new int[9];
        readonly float[] previousFit=new float[9];
        string lastClip;
        public bool Visible => look.activeSelf;
        internal GrabRegions GrabRegions {get;}
        internal SkinnedMeshRenderer Renderer => original;
        readonly MaterialPropertyBlock hidden=new MaterialPropertyBlock(),shortHem=new MaterialPropertyBlock();

        public void ApplyWardrobe(Settings settings)
        {
            hidden.SetFloat("_Cutoff",2f);
            shortHem.SetFloat("_HemCutHeight",.985f);
            original.SetPropertyBlock(settings.MintCapeOff?hidden:null,16);
            original.SetPropertyBlock(settings.MintSkirtStage>0?hidden:null,17);
            original.SetPropertyBlock(settings.MintSkirtStage==2?shortHem:null,18);
            original.SetPropertyBlock(settings.MintBootTrimOff?hidden:null,19);
        }

        // Alignment must come from the untouched scene pose, even if the first
        // outfit switch happens halfway through a seated animation.
        readonly struct Rest
        {
            internal readonly Vector3 Position, Local;
            internal readonly Quaternion Rotation;
            internal Rest(Transform bone)
            {
                Position = bone.position;
                Local = bone.localPosition;
                Rotation = bone.rotation;
            }
        }

        internal static Lazy<OriginalMintLook> Capture(GameObject model, SkinnedMeshRenderer skin)
        {
            var pose = model.GetComponentsInChildren<Transform>(true).ToDictionary(t => t, t => new Rest(t));
            var rootInverse = model.transform.worldToLocalMatrix;
            var hipInverse = pose.Keys.First(t => t.name == "腰").worldToLocalMatrix;
            return new Lazy<OriginalMintLook>(() => new OriginalMintLook(model, skin, pose, rootInverse, hipInverse));
        }

        OriginalMintLook(GameObject model, SkinnedMeshRenderer skin, Dictionary<Transform, Rest> pose,
                         Matrix4x4 rootInverse, Matrix4x4 hipInverse)
        {
            driver = model.transform;
            current = skin;
            look = UnityEngine.Object.Instantiate(Resources.Load<GameObject>("OriginalMint"),driver.parent,false);
            look.transform.SetPositionAndRotation(pose[driver].Position,pose[driver].Rotation);
            GrabRegions=new GrabRegions(look);
            original = look.GetComponentInChildren<SkinnedMeshRenderer>();
            var source = pose.Keys.ToDictionary(t=>t.name);
            var hierarchy = look.GetComponentsInChildren<Transform>(true);
            var target = hierarchy.ToDictionary(t=>t.name);
            // Desktop Mint is stored in a humanoid T pose. Bring the PMX arms
            // into the same reference pose before measuring their local-axis offsets.
            foreach (string side in new[]{"左","右"})
                foreach (var pair in new[]{("腕","ひじ"),("ひじ","手首")})
                {
                    var bone=target[side+pair.Item1];
                    var direction=pose[source[side+pair.Item2]].Position-pose[source[side+pair.Item1]].Position;
                    bone.rotation=Quaternion.FromToRotation(target[side+pair.Item2].position-bone.position,direction)*bone.rotation;
                }
            sourceHips = source["腰"];
            targetHips = target["腰"];
            pelvis = target["下半身"];
            hipOffset = hipInverse.MultiplyPoint3x4(targetHips.position);
            rootAlignment=Quaternion.Inverse(pose[driver].Rotation)*look.transform.rotation;
            // The pajama skeleton names alternate joints as midpoints. The PMX
            // skeleton counts the same joints as numbered links in its chain.
            var tailDrivers=new Dictionary<Transform,Transform>();
            Transform NextTail(Transform node)
            {
                foreach(Transform child in node)
                    if(child.name.StartsWith("Bn_m_tail_",StringComparison.Ordinal))return child;
                return null;
            }
            var sourceLink=source["Bn_m_tail_001"];
            var targetLink=target["Bn_m_tail_001"];
            while(sourceLink && targetLink)
            {
                tailDrivers.Add(targetLink,sourceLink);
                sourceLink=NextTail(sourceLink);
                targetLink=NextTail(targetLink);
            }
            chestAnchors=new ChestAnchor[2];
            for(int i=0;i<chestAnchors.Length;i++)
            {
                string name=i==0?"左胸上2":"右胸上2";
                var from=source[name];
                var to=target[name];
                chestAnchors[i]=new ChestAnchor{source=from,target=to,sourceRest=pose[from].Local,targetRest=to.localPosition};
            }
            var bindings=new List<Joint>();
            foreach(var bone in hierarchy)
            {
                string key=bone.name;
                if (key.StartsWith("_") || key.Contains("_qun") || key.Contains("_xiu")) continue;
                if (key.EndsWith("D") && (key.Contains("足") || key.Contains("ひざ"))) key=key.Substring(0,key.Length-1);
                if (!tailDrivers.TryGetValue(bone,out var reference) && !source.TryGetValue(key,out reference)) continue;
                bindings.Add(new Joint {source=reference,target=bone,alignment=Quaternion.Inverse(pose[reference].Rotation)*bone.rotation});
            }
            joints=bindings.ToArray();
            var garment=new List<Panel>();
            foreach (var bone in hierarchy.Where(t=>t.name.Contains("_qun") && t.parent==pelvis))
            {
                var local=rootInverse.MultiplyPoint3x4(bone.position);
                var left=target["左足"]; var right=target["右足"];
                var thigh=Vector3.Distance(left.position,bone.position)<Vector3.Distance(right.position,bone.position)?left:right;
                garment.Add(new Panel{root=bone,thigh=thigh,rest=Quaternion.Inverse(pelvis.rotation)*bone.rotation,
                    legRest=Quaternion.Inverse(pelvis.rotation)*thigh.rotation,gain=Mathf.Abs(local.x)<.04f?.48f:.78f});
            }
            panels=garment.ToArray();
            var face=new Dictionary<string,int>();
            string ShapeName(string value) => value.Substring(value.LastIndexOf('.')+1);
            for(int i=0;i<current.sharedMesh.blendShapeCount;i++) face[ShapeName(current.sharedMesh.GetBlendShapeName(i))]=i;
            var expressions=new List<Shape>();
            for(int i=0;i<original.sharedMesh.blendShapeCount;i++)
                if(face.TryGetValue(ShapeName(original.sharedMesh.GetBlendShapeName(i)),out int index))
                    expressions.Add(new Shape{source=index,target=i});
            shapes=expressions.ToArray();
            for(int i=0;i<fitShapes.Length;i++)
                fitShapes[i]=original.sharedMesh.GetBlendShapeIndex("Fit_"+fitClips[i/3]+"_"+fitFrames[i%3]);
            look.SetActive(false);
        }

        public void Show(bool selected)
        {
            current.forceRenderingOff=selected;
            look.SetActive(selected);
        }

        public void Sample(MotionPlayerV2 motion)
        {
            if (!Visible) return;
            look.transform.SetPositionAndRotation(driver.position,driver.rotation*rootAlignment);
            look.transform.localScale=driver.localScale;

            foreach(var joint in joints)
                joint.target.rotation=joint.source.rotation*joint.alignment;
            targetHips.position=sourceHips.TransformPoint(hipOffset);
            foreach(var anchor in chestAnchors)
            {
                // Apply the spring displacement around the model's own neutral shape.
                var delta=anchor.source.parent.TransformVector(anchor.source.localPosition-anchor.sourceRest);
                anchor.target.localPosition=anchor.targetRest+anchor.target.parent.InverseTransformVector(delta);
            }
            // The PMX skirt roots attach to the pelvis. Rotate each panel toward its
            // supporting thigh while keeping all subsequent PMX links and weights.
            foreach(var panel in panels)
            {
                var swing=Quaternion.Inverse(pelvis.rotation)*panel.thigh.rotation*Quaternion.Inverse(panel.legRest);
                panel.root.rotation=pelvis.rotation*Quaternion.Slerp(Quaternion.identity,swing,panel.gain)*panel.rest;
            }
            foreach(var shape in shapes)
                original.SetBlendShapeWeight(shape.target,current.GetBlendShapeWeight(shape.source));
            ApplyGarmentFit(motion);
        }

        void ApplyGarmentFit(MotionPlayerV2 motion)
        {
            if(fitShapes[0]<0)return;
            if(lastClip!=motion.ClipName)
            {
                for(int i=0;i<fitShapes.Length;i++)previousFit[i]=original.GetBlendShapeWeight(fitShapes[i]);
                lastClip=motion.ClipName;
            }
            int clipIndex=Array.IndexOf(fitClips,lastClip);
            float frame=motion.SampleTime*60;
            int lo=frame<fitFrames[0]||frame>=fitFrames[2]?2:frame<fitFrames[1]?0:1;
            int hi=(lo+1)%3;
            float cycle=motion.ClipDuration*60;
            float end=fitFrames[hi]+(hi==0?cycle:0);
            float weight=Mathf.InverseLerp(fitFrames[lo],end,frame+(frame<fitFrames[0]?cycle:0));
            for(int i=0;i<fitShapes.Length;i++)
            {
                float target=i/3!=clipIndex?0:i%3==lo?1-weight:i%3==hi?weight:0;
                original.SetBlendShapeWeight(fitShapes[i],Mathf.Lerp(previousFit[i],100*target,motion.BlendAmount));
            }
        }
    }
}
