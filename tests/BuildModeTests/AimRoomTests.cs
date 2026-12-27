using System;using UnityEngine;using BuildModeMod;using Xunit;
namespace BuildModeTests { public class AimRoomTests{
 static readonly Bounds Box=new Bounds(new Vector3(0,0.5f,0),new Vector3(2,1,0.8f));
 static readonly Quaternion Q=new Quaternion(0,0,0,1);
 // room: floor y=0, wall z=5 (normal -z), wall x=4 (normal -x), optional table top box
 static bool Room(Ray r,float range,out Vector3 p,out Vector3 n){
  float best=range+1e-4f;p=default;n=default;bool any=false;Vector3 o=r.origin,d=r.direction;
  if(d.y<-1e-6f){float t=-o.y/d.y;if(t>=0&&t<best){best=t;n=new Vector3(0,1,0);any=true;}}
  if(d.z>1e-6f){float t=(5-o.z)/d.z;if(t>=0&&t<best){best=t;n=new Vector3(0,0,-1);any=true;}}
  if(d.x>1e-6f){float t=(4-o.x)/d.x;if(t>=0&&t<best){best=t;n=new Vector3(-1,0,0);any=true;}}
  p=o+d*best;return any;}
 static Vector3 P(Vector3 o,Vector3 d,float yaw,bool m,out float s)=>Aim.Place(new Ray(o,d),Box,Aim.Yaw(yaw),0,m,Room,out s);
 static Vector3 V(float x,float y,float z)=>new Vector3(x,y,z);
 static void N(Vector3 w,Vector3 g){Assert.True(Math.Abs(w.x-g.x)<.002&&Math.Abs(w.y-g.y)<.002&&Math.Abs(w.z-g.z)<.002,$"want {w.x} {w.y} {w.z} got {g.x} {g.y} {g.z}");}
 [Fact]public void Open(){N(V(0,0,2),P(V(0,2,0),V(0,-1,1),0,true,out var s));Assert.Equal(0,s);}
 [Fact]public void NearWallPushedOut(){N(V(0,0,4.6f),P(V(0,2,2.9f),V(0,-1,1),0,true,out var s));N(V(0,0,4.6f),P(V(0,2,2.9f),V(0,-1,1),0,false,out s));}
 [Fact]public void MagnetPulls(){N(V(0,0,4.6f),P(V(0,2,2.5f),V(0,-1,1),0,true,out var s));N(V(0,0,4.5f),P(V(0,2,2.5f),V(0,-1,1),0,false,out s));}
 [Fact]public void WallAim(){N(V(0,0,4.6f),P(V(0,2,0),V(0,0,1),0,true,out var s));}
 [Fact]public void WallAimStraightens(){var g=P(V(0,2,0),V(0,0,1),12,true,out var s);Assert.Equal(-12,s,2);N(V(0,0,4.6f),g);}
 [Fact]public void FloorNearWallStraightens(){var g=P(V(0,2,2.9f),V(0,-1,1),-15,true,out var s);Assert.Equal(15,s,2);N(V(0,0,4.6f),g);}
 [Fact]public void FortyFiveStays(){P(V(0,2,2.9f),V(0,-1,1),45,true,out var s);Assert.Equal(0,s,2);}
 [Fact]public void FortyFiveOutOfWall(){var g=P(V(0,2,2.9f),V(0,-1,1),45,true,out var s);Assert.Equal(5-(1f+.4f)*.70711f,g.z,2);}
 [Fact]public void Corner(){N(V(3,0,4.6f),P(V(3.9f,2,2.95f),V(0,-1,1),0,true,out var s));}
 [Fact]public void QuarterTurn(){N(V(0,0,4),P(V(0,2,2.9f),V(0,-1,1),90,true,out var s));}
 [Fact]public void LookUpDoesNotLift(){var g=P(V(0,2,-20),V(0,.5f,1),0,true,out var s);Assert.Equal(0,g.y,3);}
 [Fact]public void ContinuousAtReach(){var a=P(V(0,2,-20),V(0,-2,7.7f),0,true,out var s);var b=P(V(0,2,-20),V(0,-2,7.8f),0,true,out s);Assert.True(Math.Abs(a.z-b.z)<.15&&Math.Abs(a.y-b.y)<.01);}
 [Fact]public void Lying(){ // a model on its back: x -90
  var q=new Quaternion(-0.70710678f,0,0,0.70710678f);var box=new Bounds(V(0,0,.5f),V(2,.8f,1));
  var g=Aim.Place(new Ray(V(0,2,2.9f),V(0,-1,1)),box,Aim.Yaw(10)*q,0,true,Room,out var s);Assert.Equal(-10,s,1);N(V(0,0,4.6f),g);}
 [Fact]public void AroundCount(){int n=0;foreach(var r in Aim.Around(new Ray(V(0,0,0),V(0,0,1)))){n++;Assert.InRange(r.direction.z,.999f,1f);}Assert.Equal(16,n);}
}
}
