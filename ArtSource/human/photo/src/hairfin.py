# 髪の毛束の板・面の向き（毛すじ・毛穴）・つやの画像を作る
import numpy as np, cv2, ras, sys
from scipy.spatial import cKDTree
from headbake import uv
rng=np.random.default_rng(11); al=cv2.imread('head_alb_raw.png').astype(np.float32); R=al.shape[0]; f=np.load('head_fin.npz'); V,T=f['V'],f['T']; hp=f['hp']; g=np.load('gh.npz')
mt,i,b=uv(R); A=lambda a:ras.interp(i,b,a[g['T'][mt]]); X=A(V); hv=A(hp[:,None])[...,0]; N_=ras.vnormals(V,T); Nn=A(N_); L=np.log(al.mean(-1)+10); G=lambda x,s:cv2.GaussianBlur(x,(0,0),s*R/2048)
ok=cv2.imread('head_ok.png',0)
# 毛の流れ
Jx=cv2.Sobel(G(L,1),cv2.CV_32F,1,0); Jy=cv2.Sobel(G(L,1),cv2.CV_32F,0,1); k=16; a,b2,c=G(Jx*Jx,k),G(Jx*Jy,k),G(Jy*Jy,k); th=.5*np.arctan2(2*b2,a-c)+np.pi/2; coh=np.sqrt((a-c)**2+4*b2**2)/(a+c+1e-6)
dXu=cv2.Sobel(X,cv2.CV_32F,1,0); dXv=cv2.Sobel(X,cv2.CV_32F,0,1); F=dXu*np.cos(th)[...,None]+dXv*np.sin(th)[...,None]; F/=np.maximum(np.linalg.norm(F,axis=-1,keepdims=True),1e-9)
top=V[np.argmax(V[:,2]*(hp>.8))]; wh=np.array([0.,.045,top[2]]) # つむじのあたり
out=X-wh; out-=Nn*(out*Nn).sum(-1,keepdims=True); out/=np.maximum(np.linalg.norm(out,axis=-1,keepdims=True),1e-9); sg=np.sign((F*out).sum(-1)); F*=np.where(sg==0,1,sg)[...,None]; q=np.clip(coh*2-.4,0,1)[...,None]*(ok>0)[...,None]; F=F*q+out*(1-q); F/=np.maximum(np.linalg.norm(F,axis=-1,keepdims=True),1e-9)
# 毛すじ：流れにそってぼかした雑音
det=(dXu**2).sum(-1)*(dXv**2).sum(-1)-((dXu*dXv).sum(-1))**2; a1=(F*dXu).sum(-1); a2=(F*dXv).sum(-1); uu,vv,uv_=(dXu**2).sum(-1),(dXv**2).sum(-1),(dXu*dXv).sum(-1); fu=(vv*a1-uv_*a2)/np.maximum(det,1e-24); fv=(uu*a2-uv_*a1)/np.maximum(det,1e-24); nn_=np.maximum(np.hypot(fu,fv),1e-12); fu=(fu/nn_).astype(np.float32); fv=(fv/nn_).astype(np.float32)
yy_,xx_=np.mgrid[0:R,0:R].astype(np.float32); nz=G(rng.normal(0,1,(R,R)).astype(np.float32),.9); nz/=nz.std(); ac=nz.copy(); LL=int(26*R/2048)
for sg_ in(1,-1):
    px,py=xx_.copy(),yy_.copy()
    for _ in range(LL): du=cv2.remap(fu,px,py,cv2.INTER_LINEAR); dv=cv2.remap(fv,px,py,cv2.INTER_LINEAR); px+=sg_*du; py+=sg_*dv; ac+=cv2.remap(nz,px,py,cv2.INTER_LINEAR)
ac/=ac[(hv>.8)&(i>=0)].std(); br=G(rng.normal(0,1,(R,R)).astype(np.float32),9); br/=br.std(); mis=G((ok==0).astype(np.float32),5); hh=np.clip((hv-.6)/.2,0,1); al=np.clip(al*np.exp((ac*(.10+.42*mis)+br*.12*mis)*hh)[...,None],0,255); 
lm=al.mean(-1); al*=np.where(hv>.7,np.minimum(1,(52+.18*(lm-52))/np.maximum(lm,1)),1)[...,None] # 白い点をおさえる
from headbake import fill; al=np.clip(fill(al,cv2.erode((i>=0).astype(np.uint8),np.ones((3,3)))>0),0,255); cv2.imwrite('head_alb.png',al); L=np.log(al.mean(-1)+10)
# 面の向き：明るさの細かい変わりを高さとみなす
hs=np.clip((hv-.4)/.3,0,1); hgt=np.clip(G(L,.8)-G(L,7),-.35,.35)*(1-hs)*1.1+np.clip(G(L,.7)-G(L,4),-.5,.5)*hs*.75
ok=cv2.imread('head_ok.png',0); hgt*=np.maximum(G(cv2.erode((ok>0).astype(np.float32),np.ones((9,9))),4),hs)
sd=cv2.erode((i>=0).astype(np.uint8),np.ones((3,3))).astype(np.float32); hgt*=G(sd,1)*sd
dx=cv2.Sobel(hgt,cv2.CV_32F,1,0,ksize=3)*R/2048*1.0; dy=cv2.Sobel(hgt,cv2.CV_32F,0,1,ksize=3)*R/2048*1.0; n=np.stack([-dx,dy,np.ones_like(dx)],-1); n/=np.linalg.norm(n,axis=-1,keepdims=True); cv2.imwrite('head_nrm.png',((n*.5+.5)*255).astype(np.uint8)[...,::-1])
rg=.50+.28*hs; yy=X[...,2]; rg=np.where(yy<1.50,np.maximum(rg,.6),rg); cv2.imwrite('head_rgh.png',(np.clip(rg,0,1)*255).astype(np.uint8))
us=np.unique(T); m=hp[us]>.6; hv_=us[m]; kt=cKDTree(V[hv_]); pix=np.stack(np.where((hv>.75)&(cv2.erode((i>=0).astype(np.uint8),np.ones((41,41)))>0)),1)
# 面積にそって根もとを選ぶ
P0=X[pix[:,0],pix[:,1]]; F0=F[pix[:,0],pix[:,1]]; kp=cKDTree(P0[::7]); Fp=F0[::7]; NC=int(sys.argv[1]) if len(sys.argv)>1 else 300
tri=T[(hp[T]>.72).all(1)]; ar=np.linalg.norm(np.cross(V[tri[:,1]]-V[tri[:,0]],V[tri[:,2]]-V[tri[:,0]]),axis=1); 
# 上と輪郭に多め
cz=V[tri].mean(1)[:,2]; ar=ar*(1+2.2*np.clip((cz-1.66)/.05,0,1)); ch=rng.choice(len(tri),NC,p=ar/ar.sum()); r=rng.random((NC,2)); r[r.sum(1)>1]=1-r[r.sum(1)>1]; roots=V[tri[ch,0]]*(1-r.sum(1))[:,None]+V[tri[ch,1]]*r[:,:1]+V[tri[ch,2]]*r[:,1:]
CV=[];CT=[];CU=[];SEG=4
for c_ in range(NC):
    p=roots[c_]; tp=np.clip((p[2]-1.62)/.07,0,1); ln=(.012+.026*tp)*rng.uniform(.7,1.25); w0=(.005+.006*tp)*rng.uniform(.8,1.3); lift=(.0006+.0024*tp)*rng.uniform(.3,1.3)*(1-.6*np.exp(-((p[0])**2+(p[1]-.045)**2)/.03**2)); col=rng.integers(0,4); pts=[];sid=[]; q=p.copy(); dirp=None
    for s in range(SEG+1):
        d_,j=kt.query(q,k=3); nn=(N_[hv_][j]/(d_[:,None]+1e-4)).sum(0); nn/=np.linalg.norm(nn); base=(V[hv_][j]/(d_[:,None]+1e-4)).sum(0)/(1/(d_+1e-4)).sum(); q=q-nn*((q-base)@nn)
        fl=Fp[kp.query(q,k=40)[1]].mean(0); fl-=nn*(fl@nn); fl/=max(np.linalg.norm(fl),1e-6)
        if dirp is not None: fl=fl*.45+dirp*.55; fl/=np.linalg.norm(fl)
        dirp=fl; t=s/SEG; h_=.0004+lift*np.sin(np.pi*min(1,t*.62)); sd=np.cross(nn,fl); pts.append(q+nn*h_); sid.append(sd*(w0*(1-.35*t)/2)); q=q+fl*ln/SEG
    o=len(CV)
    for s in range(SEG+1): CV+=[pts[s]-sid[s],pts[s]+sid[s]]
    u0,u1=col/4+.01,(col+1)/4-.01
    for s in range(SEG):
        a_=o+2*s; v0,v1=1-s/SEG,1-(s+1)/SEG; CT+=[(a_,a_+1,a_+3),(a_,a_+3,a_+2)]; CU+=[[(u0,v0),(u1,v0),(u1,v1)],[(u0,v0),(u1,v1),(u0,v1)]]
CV=np.array(CV); d_,j=cKDTree(V[us]).query(CV); np.savez('cards.npz',V=CV,T=np.array(CT),U=np.array(CU),W=f['W'][us][j]); print('毛束の三角形',len(CT))
# 毛束の画像（4 種類）
CW,CH=512,512; al_=np.zeros((CH,CW),np.float32); co=np.zeros((CH,CW),np.float32); med=np.median(al[(hv>.85)&(ok>0)],0); hi=np.percentile(al[(hv>.85)&(ok>0)],80,axis=0); print('髪の色',med,hi)
for c_ in range(4):
    for s in range(34+8*c_):
        x0=rng.normal(.5,.17); x1=x0+rng.normal(0,.10); amp=rng.normal(0,.03); e=rng.uniform(.55,1.0); st=rng.uniform(0,.1); v=rng.uniform(.25,1.2); pr=None
        for y in np.arange(st,e,.004):
            t=(y-st)/(e-st); x=x0*(1-t)+x1*t+amp*np.sin(3*t); x=np.clip(x,.05,.95); px=(c_+x)*CW/4; w_=1.25*(1-t**3); al1=min(1,t*10)
            cv2.circle(al_,(int(px*8),int(y*CH*8)),int(max(.5,w_)*8),float(al1),-1,cv2.LINE_AA,3); cv2.circle(co,(int(px*8),int(y*CH*8)),int(max(.5,w_)*8),float(v),-1,cv2.LINE_AA,3)
co=cv2.GaussianBlur(co,(0,0),.7); I=med+(hi-med)*np.clip(co,0,1.3)[...,None]*.8; bg=(al_<.05); I[bg]=med; cv2.imwrite('cards.png',np.dstack([np.clip(I,0,255),np.clip(al_,0,1)*255]).astype(np.uint8))
