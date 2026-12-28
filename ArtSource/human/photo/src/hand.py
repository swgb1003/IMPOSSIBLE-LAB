# 手の写真（甲・手のひら）→ 手の画像。 hand.py 甲の写真 手のひらの写真 R
import numpy as np, cv2, sys, ras, skin, warp
from headbake import mband, fill
Pz=np.load('rest.npz'); V=Pz['Body/v']; T=Pz['Body/t']; U=Pz['Body/uv']; W=Pz['Body/w']; R=int(sys.argv[3]); LW=np.array([.07,.72,.21])
sel=lambda s:np.where((V[T][...,0]*s>.3).all(1))[0]; tl,tr=sel(1),sel(-1); Ul=U[tl].copy(); Ur=U[tr].copy(); Ur[...,0]=1-Ur[...,0]
from scipy.spatial import cKDTree
def cen(t,U_,s): c=V[T[t]].mean(1)*np.array([s,1,1]); return c,U_.mean(1)
cl,ul=cen(tl,Ul,1); cr,ur=cen(tr,Ur,-1); d_,j_=cKDTree(cl).query(cr); g_=(d_<.001)&(ur[:,1]<.3)&(ul[j_][:,1]<.3); D=ul[j_][g_]-ur[g_]; sh_=np.median(D,0); print('左右の対応',g_.mean(),'ずれ',sh_,'ばらつき',np.abs(D-sh_).max(0)); Ur=Ur+sh_
print('左右の UV のずれ',Ul.reshape(-1,2).min(0),Ul.reshape(-1,2).max(0),Ur.reshape(-1,2).min(0),Ur.reshape(-1,2).max(0))
hl=(Ul[...,1]<.3).all(1); hr=(Ur[...,1]<.3).all(1); lo=np.minimum(Ul[hl].reshape(-1,2).min(0),Ur[hr].reshape(-1,2).min(0)); hi=np.maximum(Ul[hl].reshape(-1,2).max(0),Ur[hr].reshape(-1,2).max(0)); print('手の範囲',lo,hi,'手首の三角形',(~hl).sum(),(~hr).sum())
f=lambda u:np.array([.012,.012])+(u-lo)/(hi-lo)*np.array([.976,.86])
def strip(Vt):  # 手首：まわりの角度と長さで上の帯に置く
    x=np.abs(Vt[...,0]); c=np.array([-.015,1.39]); q=Vt[...,1:]-Vt[...,1:].reshape(-1,2).mean(0); an=np.arctan2(q[...,1],q[...,0])/(2*np.pi)+.5; m_=an.max(1)-an.min(1)>.5; an=np.where(m_[:,None]&(an<.5),an+1,an); return np.stack([.02+an*.6,.90+np.clip((x-x.min())/max(1e-6,x.max()-x.min()),0,1)*.09],-1)
Ul,Ur=f(Ul),f(Ur); Ul[~hl]=strip(V[T[tl]][~hl]); Ur[~hr]=strip(V[T[tr]][~hr])
P2=np.stack([Ul[...,0]*R,(1-Ul[...,1])*R],-1); i,b,_=ras.raster(P2,np.zeros(P2.shape[:2]),R,R); Tl=T[tl]; N=ras.vnormals(V,T); X=ras.interp(i,b,V[Tl]); Nn=ras.interp(i,b,N[Tl]); Nn/=np.maximum(np.linalg.norm(Nn,axis=-1,keepdims=True),1e-9)
import scipy.sparse as sp
C=np.array([.79,-.015,1.39]); SZ=.28
def px(X,s,W_): return np.stack([(-(X[...,0]-C[0])/SZ+.5)*W_ if s>0 else (-(X[...,0]-C[0])/SZ+.5)*W_, (s*(X[...,1]-C[1])*-1/SZ*-1+.5)*W_ if s>0 else ((-(X[...,1]-C[1])/SZ)*-1*-1+.5)*W_],-1)
cs=[];ws=[];TG=skin.s2l(np.array([130.,158.,206.])); ts=np.log(TG); tl_=ts@LW; m=i>=0; r_=R/1024; G=lambda x,s:cv2.GaussianBlur(x.astype(np.float32),(0,0),s*r_)
for n,img,s in(('back',sys.argv[1],1),('palm',sys.argv[2],-1)):
    im=cv2.imread(img); a=cv2.imread(f'bv/h_{n}.png',-1); im=cv2.resize(im,(1024,1024),interpolation=cv2.INTER_CUBIC); W_=1024; mh=cv2.resize(a,(W_,W_),interpolation=cv2.INTER_AREA)
    q=px(V[Tl],s,W_); k,_,zb=ras.raster(q,-s*V[Tl][...,2],W_,W_); mod=(k>=0).astype(np.uint8); isk=(mh[...,3]>128)&(mh[...,0].astype(int)<mh[...,2].astype(int)-8); print(n,'写し方のずれ',(mod.astype(bool)&isk).sum()/max(1,(mod.astype(bool)|isk).sum()))
    y=cv2.cvtColor(im,cv2.COLOR_BGR2YCrCb); fb=im.astype(np.float32); bgc=np.median(fb[:60].reshape(-1,3),0); sk=(np.abs(fb-bgc).max(-1)>34)&~((fb[...,0]>fb[...,2]+4)); sk=cv2.morphologyEx(sk.astype(np.uint8),cv2.MORPH_OPEN,np.ones((7,7)))>0; sk[:,int(W_*.755):]=0; sk=sk&~cv2.dilate(((fb[...,0]>fb[...,2]+40)).astype(np.uint8),np.ones((7,7))).astype(bool); sk=cv2.morphologyEx(sk.astype(np.uint8),cv2.MORPH_CLOSE,np.ones((5,5))); ff=sk.copy(); cv2.floodFill(ff,np.zeros((W_+2,W_+2),np.uint8),(0,0),1); sk=((sk>0)|(ff==0)); nn_,l_,st_,_=cv2.connectedComponentsWithStats(cv2.morphologyEx(sk.astype(np.uint8),cv2.MORPH_OPEN,np.ones((3,3)))); sk=(l_==1+np.argmax(st_[1:,4])).astype(np.uint8); modv=(isk).astype(np.uint8); wr=np.where(modv.any(0))[0].max()-4; A=sk.copy(); B=modv.copy()
    u=warp.register([(A,B,1.)],W_,sig=(24,18,13,10)); o=warp.apply(im,u); v=o.copy(); v[cv2.morphologyEx(modv,cv2.MORPH_GRADIENT,np.ones((3,3)))>0]=(0,255,255); w0=im.copy(); w0[cv2.morphologyEx(sk,cv2.MORPH_GRADIENT,np.ones((3,3)))>0]=(255,0,255); cv2.imwrite(f'bv/wh_{n}_v.jpg',np.hstack([w0,v])); cv2.imwrite(f'bv/wh_{n}.png',o)
    q=px(X,s,W_); z=-s*X[...,2]; zz=cv2.remap(zb,(q[...,0]-.5).astype(np.float32),(q[...,1]-.5).astype(np.float32),cv2.INTER_NEAREST); c=Nn[...,2]*s; yo=cv2.cvtColor(np.clip(o,0,255).astype(np.uint8),cv2.COLOR_BGR2YCrCb); ok=cv2.erode(((yo[...,1]>138)&(yo[...,0]>45)).astype(np.uint8),np.ones((5,5))).astype(np.float32); l=cv2.remap(ok,(q[...,0]-.5).astype(np.float32),(q[...,1]-.5).astype(np.float32),cv2.INTER_LINEAR)
    w=np.clip((c-.08)/.92,0,1)*(z<=zz+.004)*m*np.clip(l*2-1,0,1); c_=cv2.remap(o.astype(np.float32),(q[...,0]-.5).astype(np.float32),(q[...,1]-.5).astype(np.float32),cv2.INTER_CUBIC).clip(0,255)
    lg=np.log(np.maximum(skin.s2l(c_),2e-3)); vd=(w>.05); med=np.median(lg[w>.3],0); lg=lg-med; y_=lg@LW; ch=lg-y_[...,None]; lo_=G(np.clip(y_,-1,1)*vd,60)/np.maximum(G(vd,60),1e-2); y_=y_-lo_*.7; t=ts+(np.array([-.02,.0,.02]) if n=='palm' else 0)+(.05 if n=='palm' else -.06); cs.append(skin.l2s(np.exp(t+ch*.8+np.clip(y_,-.9,.5)[...,None]*.9))); ws.append(w.astype(np.float32)); print(n,'肌の色',skin.l2s(np.exp(med)).round(),'割合',vd.sum()/m.sum())
s=sum(ws); ok=(s>.02)&m; a=mband(cs,[w**2 for w in ws],5); a=np.clip(fill(a,cv2.erode(ok.astype(np.uint8),np.ones((3,3)))>0),0,255); cv2.imwrite('hand_alb.png',a); print('覆えた割合',ok[m].mean())
L=np.log(a.mean(-1)+10); h=np.clip(G(L,.7)-G(L,6),-.3,.3)*ok; dx=cv2.Sobel(h,cv2.CV_32F,1,0,ksize=3)*r_*.9; dy=cv2.Sobel(h,cv2.CV_32F,0,1,ksize=3)*r_*.9; n=np.stack([-dx,dy,np.ones_like(dx)],-1); n/=np.linalg.norm(n,axis=-1,keepdims=True); cv2.imwrite('hand_nrm.png',((n*.5+.5)*255).astype(np.uint8)[...,::-1])
np.savez('hand.npz',V=V,T=np.concatenate([T[tl],T[tr]]),U=np.concatenate([Ul,Ur]),W=W)
