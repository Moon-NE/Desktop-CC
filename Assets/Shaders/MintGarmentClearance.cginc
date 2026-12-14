float _Garment,_MintFloor,_MintRaisedKnee,_CrossSeatFit,_SeatSleeveFit,_CrossSeatWeight;
float _ChairSeatFit;
float4 _CrossSeatOrigin;
float4 _MintCapsuleA[14],_MintCapsuleB[14];
float4 _KeqingHipA,_KeqingHipB,_SeatFacing;
float4 _KeqingClothBasis[6];
float4 _KeqingLap[2];
float sphereExit(float3 d,float3 outward,float radius){
 float along=dot(d,outward);
 float disc=along*along+radius*radius-dot(d,d);
 return disc>0?max(0,sqrt(max(0,disc))-along):0;
}
float clothClearance(float3 p,float3 a,float3 b,float radius,float3 outward,bool crossSeat){
 float3 ab=b-a,d=p-a;
 // A soft silhouette keeps cloth below an approaching support from popping to its top.
 if(crossSeat){
  float best=0;
  [unroll]for(int k=0;k<=6;k++){
   float3 offset=p-lerp(a,b,k/6.0);
   float height=dot(offset,outward),width=length(offset-height*outward);
   float edge=1-smoothstep(radius-.004,radius+.029,width);
   float cap=sqrt(max(.00018,radius*radius-width*width));
   float nearSurface=1-smoothstep(radius+.024,radius+.09,length(offset));
   best=max(best,max(0,cap-height)*edge*nearSurface);
  }
  return best;
 }
 float span=max(length(ab),.00001);
 float3 axis=ab/span;
 float axial=dot(d,axis), slope=dot(outward,axis);
 float distanceToAxis=length(d-axis*clamp(axial,0,span));
 if(distanceToAxis>=radius+.065)return 0;
 float3 side=d-axial*axis,ray=outward-slope*axis;
 float aa=dot(ray,ray),bb=dot(side,ray),disc=bb*bb-aa*(dot(side,side)-radius*radius);
 float travel=max(sphereExit(d,outward,radius),sphereExit(p-b,outward,radius));
 if(disc>0&&aa>.00001){
  float exitDistance=(sqrt(disc)-bb)/aa;
  float along=axial+exitDistance*slope;
  if(along>=0&&along<=span)travel=max(travel,exitDistance);
 }
 return travel*(1-smoothstep(radius+.012,radius+.065,distanceToAxis));
}
float3 FitGarmentPose(float3 p,float3 n,float4 color,float2 tag,bool crossSeat){
 float sleeveSide=tag.x;
 bool sleeve=crossSeat && _SeatSleeveFit>.5 && _Garment>1.5 && sleeveSide>.15 && sleeveSide<.85;
 float coverage=_Garment>2.5?color.r:1;
 if(_Garment>.5&&coverage>.01){
  float3 original=p;
  [loop]for(int iteration=0;iteration<3;iteration++)[loop]for(int j=0;j<14;j++){
   // Hair is already fitted to Mint's face; do not inflate it with the hand/head collider.
   if(j==2&&(_Garment<1.5||_Garment>2.5))continue;
   // The fitted upper part of Mint's coat already follows the body skin.
   // Project only against the legs; upper capsules pull its lapels over the chest.
   if(_Garment>1.5&&_Garment<2.5&&(j<3||j>6))continue;
   float3 a=_MintCapsuleA[j].xyz,ab=_MintCapsuleB[j].xyz-a;
   float3 center=a+ab*saturate(dot(p-a,ab)/max(dot(ab,ab),.000001));float3 d=p-center;
   float r=_MintCapsuleA[j].w+(_Garment>1.5?.005:.010);float len=length(d);
   if(len<r&&_MintCapsuleA[j].w>0)p=center+(len>.00001?d/len:normalize(n))*r;
  }
  p.y=max(p.y,_MintFloor-.012);
  float3 offset=p-original;
  float maxShift=_Garment>2.5?.018:_Garment>1.5?.025:.035;
  p=original+offset*(coverage*min(1,maxShift/max(length(offset),.00001)));
  if(_Garment>2.5&&color.g>.01){
   float2 radial=color.ba*2-1;
   float radialLength=max(length(radial),.001);
   float layer=clamp((radialLength/3-.108)*.24,0,.032);
   radial/=radialLength;
   float3 outer=normalize(radial.x*_KeqingClothBasis[0].xyz+radial.y*_KeqingClothBasis[1].xyz);
   float3 left=radial.x*_KeqingClothBasis[2].xyz+radial.y*_KeqingClothBasis[3].xyz;
   float3 right=radial.x*_KeqingClothBasis[4].xyz+radial.y*_KeqingClothBasis[5].xyz;
   float follow=smoothstep(.085,.24,length(p-(_KeqingHipA.xyz+_KeqingHipB.xyz)*.5));
   float3 direction=normalize(lerp(outer,lerp(left,right,smoothstep(-.45,.45,radial.x)),follow)+outer*.001);
   // Use a single outward direction for the union of hips and thighs. A second
   // collider must not drive a corrected hem back through the first one.
   float travel=clothClearance(p,_KeqingHipA.xyz,_KeqingHipB.xyz,_KeqingHipA.w+layer,direction,crossSeat);
   [unroll]for(int leg=3;leg<=4;leg++){
    float3 hip=_MintCapsuleA[leg].xyz,knee=_MintCapsuleB[leg].xyz;
    float t=saturate(dot(p-hip,knee-hip)/max(dot(knee-hip,knee-hip),.000001));
    travel=max(travel,clothClearance(p,hip,knee,lerp(.111,.068,t)+layer,direction,crossSeat));
   }
   p+=direction*(saturate(color.g*3)*min(.19,travel));
   // A raised knee can cross the hem between two frames. Keep the front
   // panels on the upper side of the thigh throughout that bend.
   [unroll]for(int k=0;k<2;k++){
    float3 hip=_MintCapsuleA[3+k].xyz,ab=_MintCapsuleB[3+k].xyz-hip;
    float span=max(length(ab),.0001);
    float3 axis=ab/span,lift=_KeqingLap[k].xyz,d=p-hip;
    float along=dot(d,axis),width=abs(dot(d,cross(axis,lift)));
    float highKnee=smoothstep(-.05,.60,axis.y);
    float radius=lerp(.119,.090,saturate(along/span))+layer+.032*highKnee;
    float height=sqrt(max(.0012,radius*radius-width*width))+.015+.012*highKnee;
    float footprint=(1-smoothstep(radius,radius+.040,width))*smoothstep(-.06,.012,along)*(1-smoothstep(span,span+.065,along));
    float frontWeight=smoothstep(.06,.67,radial.y)*saturate(color.g*4)*_KeqingLap[k].w;
    p+=lift*(min(.22,max(0,height-dot(d,lift)))*footprint*frontWeight);
   }
  }
  if(!crossSeat&&_MintRaisedKnee>0&&((_Garment>1.5&&_Garment<2.5)||(_Garment>2.5&&color.g>.01))){
   // Measure clearance across the elevated thigh, not along its steep axis.
   // A shared direction keeps one leg from pushing a panel into the other.
   int high=_MintCapsuleB[3].y>_MintCapsuleB[4].y?3:4;
   float3 thigh=normalize(_MintCapsuleB[high].xyz-_MintCapsuleA[high].xyz);
   float3 lift=normalize(float3(0,1,0)-thigh*clamp(thigh.y,-.999,.999)+float3(0,.0001,0));
   float travel=0;
   [unroll]for(int leg=3;leg<5;leg++){
    float3 hip=_MintCapsuleA[leg].xyz,knee=_MintCapsuleB[leg].xyz;
    float3 axis=knee-hip;
    float u=saturate(dot(p-hip,axis)/max(.00001,dot(axis,axis)));
    travel=max(travel,clothClearance(p,hip,knee,lerp(.128,.099,u),lift,crossSeat));
   }
   p+=lift*(min(.27,travel)*_MintRaisedKnee);
  }
 }
 if(crossSeat && _Garment>1.5 && coverage>.01 && !sleeve){
  // A crossed lap supports loose fabric from underneath along both thighs.
  float rise=0;
  [unroll]for(int leg=3;leg<=4;leg++){
   float3 hip=_MintCapsuleA[leg].xyz,knee=_MintCapsuleB[leg].xyz,axis=knee-hip;
   float t=saturate(dot(p-hip,axis)/max(dot(axis,axis),.00001));
   float radius=lerp(.128,.074,t);
   rise=max(rise,clothClearance(p,hip,knee,radius,float3(0,1,0),crossSeat));
  }
  p.y+=min(rise,.215)*saturate(coverage*3);
 }
 if(crossSeat && _SeatSleeveFit>.5 && _Garment>2.5 && color.g>.08 && !sleeve){
  float3 hip=(_MintCapsuleA[3].xyz+_MintCapsuleA[4].xyz)*.5;
  float3 knees=(_MintCapsuleB[3].xyz+_MintCapsuleB[4].xyz)*.5;
  float3 back=normalize(float3(hip.x-knees.x,0,hip.z-knees.z));
  // The lap fabric lies behind the forearms and rests over the two thighs.
  [unroll]for(int layer=0;layer<2;layer++){
   float retreat=0;
   [unroll]for(int joint=7;joint<=10;joint++){
    float r=joint<9?.069:.055;
    retreat=max(retreat,clothClearance(p,_MintCapsuleA[joint].xyz,_MintCapsuleB[joint].xyz,r,back,crossSeat));
   }
   p+=back*min(.19,retreat)*saturate(color.g*4);
   float support=0;
   [unroll]for(int leg=3;leg<=4;leg++){
    float3 a=_MintCapsuleA[leg].xyz,b=_MintCapsuleB[leg].xyz;
    float t=saturate(dot(p-a,b-a)/max(.00001,dot(b-a,b-a)));
    support=max(support,clothClearance(p,a,b,lerp(.128,.074,t),float3(0,1,0),crossSeat));
   }
   p.y+=min(.16,support)*saturate(color.g*4);
  }
 }
 if(sleeve){
  int side=sleeveSide>.5?1:0;
  [unroll]for(int sweepIndex=0;sweepIndex<2;sweepIndex++){
   [unroll]for(int j=0;j<2;j++){
    int bone=7+side+j*2;
    float3 a=_MintCapsuleA[bone].xyz,ab=_MintCapsuleB[bone].xyz-a;
    float t=saturate(dot(p-a,ab)/max(.000001,dot(ab,ab)));
    float3 delta=p-(a+t*ab);
    float r=j==0?lerp(.052,.042,t):lerp(.045,.028,t);
    float dist=length(delta);
    p+=(dist>.0001?delta/dist:n)*max(0,r-dist);
   }
  }
 }
 if(crossSeat && _SeatSleeveFit>.5 && _Garment>2.5 && tag.y>.5){
  // Two soft folds in the seated lap keep the left upper arm and right cuff clear.
  float sn=_SeatFacing.x,cs=_SeatFacing.z;
  float3 relative=p-_CrossSeatOrigin.xyz;
  float3 loc=float3(cs*relative.x-sn*relative.z,relative.y,sn*relative.x+cs*relative.z);
  float shoulderFold=1-smoothstep(.48,1.31,length((loc-float3(-.150,.315,.144))/float3(.096,.104,.126)));
  float cuffFold=1-smoothstep(.48,1.31,length((loc-float3(.107,.232,.276))/float3(.080,.070,.083)));
  float3 fold=shoulderFold*float3(-.040,-.035,0)+cuffFold*float3(0,0,-.033);
  p+=float3(cs*fold.x+sn*fold.z,fold.y,-sn*fold.x+cs*fold.z);
 }
 return p;
}

float4 _WhaleLeftToe,_WhaleRightToe;
float4 _ColumbinaSupport;
float3 FitMintGarment(float3 p,float3 n,float4 color,float2 tag){
 if(_Garment>5.5){
  if(color.r<.002)return p;
  float3 fitted=p;
  // The bones carry the drape. Correct residual crossings between adjacent links,
  // leaving head attachments and the fitted bodice at their authored positions.
  [loop]for(int j=0;j<14;j++){
   if(j==2)continue;
   float3 a=_MintCapsuleA[j].xyz,ab=_MintCapsuleB[j].xyz-a;
   float3 axis=a+ab*saturate(dot(fitted-a,ab)/max(.000001,dot(ab,ab)));
   float3 delta=fitted-axis;
   float dist=length(delta),radius=_MintCapsuleA[j].w+.006;
   if(dist<radius && dist>.00001)fitted+=delta*((radius-dist)/dist);
  }
  float3 offset=fitted-p;
  fitted=p+offset*min(1,.034/max(length(offset),.00001));
  fitted.y+=max(0,_ColumbinaSupport.x-fitted.y)*_ColumbinaSupport.y;
  return lerp(p,fitted,color.r);
 }
 if(_Garment>3.5){
  // Both dress layers use the same limb volumes, with room for the outer apron.
  float margin=_Garment>4.5?.026:.014;
  [unroll] for(int k=3;k<9;k++){
   float3 a,b;
   float radius;
   if(k<7){
    a=_MintCapsuleA[k].xyz;b=_MintCapsuleB[k].xyz;
    radius=_MintCapsuleA[k].w+margin;
   }else{
    a=_MintCapsuleB[k-2].xyz;
    b=k==7?_WhaleLeftToe.xyz:_WhaleRightToe.xyz;
    radius=.052+margin;
   }
   float3 segment=b-a;
   float3 delta=p-a-segment*saturate(dot(p-a,segment)/max(dot(segment,segment),.000001));
   float len=length(delta);
   if(len<radius)p+=(len>.00001?delta/len:n)*min(radius-len,.095);
  }
  return p;
 }
 if(_ChairSeatFit>0 && _Garment>1.5 && _Garment<2.5 && tag.x<.15){
  float3 hip=(_MintCapsuleA[3].xyz+_MintCapsuleA[4].xyz)*.5;
  float3 ahead=(_MintCapsuleB[3].xyz+_MintCapsuleB[4].xyz)*.5-hip;
  float front=dot(p.xz-hip.xz,normalize(ahead.xz+float2(0,.00001)));
  float rise=0;
  [unroll]for(int leg=3;leg<=4;leg++){
   float3 a=_MintCapsuleA[leg].xyz,span=_MintCapsuleB[leg].xyz-a;
   float u=saturate(dot(p.xz-a.xz,span.xz)/max(dot(span.xz,span.xz),.00001));
   float3 axis=a+u*span;float width=length(p.xz-axis.xz),radius=lerp(.116,.080,u);
   float top=axis.y+sqrt(max(.00016,radius*radius-width*width))+.006;
   rise=max(rise,max(0,top-p.y)*(1-smoothstep(radius-.003,radius+.023,width)));
  }
  p.y+=min(rise,.19)*_ChairSeatFit*smoothstep(.013,.080,front);
 }
 if(_CrossSeatFit<.5 || _CrossSeatWeight<=0)return FitGarmentPose(p,n,color,tag,false);
 float3 fitted=FitGarmentPose(p,n,color,tag,true);
 if(_CrossSeatWeight<1)fitted=lerp(FitGarmentPose(p,n,color,tag,false),fitted,_CrossSeatWeight);
 // As the back knee rises, the short jacket folds back over the thigh.
 // The longer skirt needs a small downward fold below the passing upper arm.
 float phase=_CrossSeatOrigin.w;
 if(phase>.29 && phase<.77){
  float3 local=fitted-_CrossSeatOrigin.xyz;
  if(_Garment>1.5 && _Garment<2.5 && tag.x<.15){
   float lift=smoothstep(.29,.36,phase)*(1-smoothstep(.53,.61,phase));
   float falloff=1-smoothstep(.42,1.25,length((local-float3(.18,.170,.34))/float3(.158,.158,.153)));
   fitted+=float3(-.024,.044,-.063)*(lift*falloff);
  }else if(_Garment>2.5 && tag.y>.5){
   float settle=smoothstep(.53,.59,phase)*(1-smoothstep(.69,.77,phase));
   float falloff=1-smoothstep(.42,1.25,length((local-float3(-.134,.326,.167))/float3(.085,.083,.091)));
   fitted.y-=.008*settle*falloff;
  }
 }
 return fitted;
}
float3 FitMintGarment(float3 p,float3 n,float4 color){
 return FitMintGarment(p,n,color,float2(0,0));
}
