# くつの写真（横・上）→ くつの画像。 shoe.py 横 上 R
import numpy as np, cv2, sys, ras, skin, warp
from headbake import mband, fill
Pz=np.load('rest.npz'); V=Pz['shoes05_l/v']; T=Pz['shoes05_l/t']; U=Pz['shoes05_l/uv']; R=int(sys.argv[3]); LW=np.array([.07,.72,.21]); C=np.array([.197,-.0765,.08]); SZ=.32; r_=R/1024; G=lambda x,s:cv2.GaussianBlur(x.astype(np.float32),(0,0),s*r_)
P2=np.stack([U[...,0]*R,(1-U[...,1])*R],-1); i,b,_=ras.raster(P2,np.zeros(P2.shape[:2]),R,R); N=ras.vnormals(V,T); X=ras.interp(i,b,V[T]); n=ras.interp(i,b,N[T]); n/=np.maximum(np.linalg.norm(n,axis=-1,keepdims=True),1e-9); m=i>=0
def px(X,k,W): return np.stack([((X[...,1]-C[1])/SZ+.5)*W,(.5-(X[...,2]-C[2])/SZ)*W],-1) if k=='side' else np.stack([(-(X[...,0]-C[0])/SZ+.5)*W,((X[...,1]-C[1])/SZ+.5)*W],-1)
def pmask(im):
    b=im.astype(np.float32); H,W=b.shape[:2]; m_=np.full((H,W),cv2.GC_PR_BGD,np.uint8); bgc=np.median(np.concatenate([b[:20].reshape(-1,3),b[:,:14].reshape(-1,3)]),0); d=np.abs(b-bgc).max(-1); m_[(b.mean(-1)>bgc.mean()+14)]=cv2.GC_PR_FGD; m_[d>60]=cv2.GC_PR_FGD; m_[:8]=0; m_[-8:]=0; m_[:,:8]=0; m_[:,-8:]=0; a,c=np.zeros((1,65)),np.zeros((1,65)); cv2.grabCut(im,m_,None,a,c,6,cv2.GC_INIT_WITH_MASK); r=((m_==1)|(m_==3)).astype(np.uint8); return warp.big(r,1)
cs=[];ws=[]; TG=skin.s2l(np.array([206.,209.,212.])); ts=np.log(TG); tl=ts@LW; I=np.interp; src=cv2.resize(cv2.imread('src/shoes05_diffuse.png'),(R,R),interpolation=cv2.INTER_AREA).astype(np.float32)
W=768; k5=W/500.
def edges(m,ax):  # 形の輪郭（列ごとの上下・行ごとの左右）
    a0=np.full(W,np.nan); a1=a0.copy()
    for j in range(W):
        q=np.where(m[:,j] if ax==0 else m[j])[0]
        if len(q): a0[j],a1[j]=q[0],q[-1]
    ok=~np.isnan(a0); x=np.arange(W); return I(x,x[ok],a0[ok])/k5,I(x,x[ok],a1[ok])/k5
yy,xx=np.mgrid[0:W,0:W]/k5
for k,img in(('side',sys.argv[1]),('top',sys.argv[2])):
    im=cv2.resize(cv2.imread(img),(W,W),interpolation=cv2.INTER_CUBIC); a=cv2.resize(cv2.imread(f'bv/s_{k}.png',-1),(W,W),interpolation=cv2.INTER_AREA); mod=a[...,3]>128
    if k=='side':
        t0,t1=edges(mod,0); c=np.arange(W)/k5; col=I(c,[272,283,297,320,350,380,400,425,440],[204,204,219,231,237,232,223,209,211]); mt_=np.where((c>272)&(c<440),col,t0); mb=t1
        xp=I(xx,[39,150,280,350,430,460],[33,140,272,362,436,460]); pt=I(xp,[33,38,45,80,110,140,170,200,230,255,275,293,310,335,362,385,398,415,432,447,455,460],[338,325,318,304,297,284,263,249,234,229,228,238,256,276,288,291,272,256,250,257,280,345]); pb=I(xp,[33,40,50,80,140,300,440,456,460],[358,368,378,388,394,397,394,390,380])
        v=(yy-mt_[None])/np.maximum(mb-mt_,1)[None]; sx=xp; ms=mb-np.interp(xx[0],[39,60,460],[20,34,38]); ps=pb-np.interp(xp,[33,60,460],[22,42,46]); sy=np.where(yy<ms[None],pt+(yy-mt_[None])/np.maximum(ms-mt_,1)[None]*(ps-pt),ps+(yy-ms[None])/np.maximum(mb-ms,1)[None]*(pb-ps)); use=(v>-.01)&(v<1.01)
    else:
        l,r=edges(mod,1); yp=I(yy,[38,130,282,460],[33,150,325,462]); pl=I(yp,[33,40,50,70,100,150,200,250,300,350,400,440,462],[245,226,214,201,187,172,167,172,182,187,192,205,232]); pr=I(yp,[33,40,50,70,100,150,200,250,300,350,400,440,462],[256,275,287,300,313,328,332,328,321,318,313,297,270])
        u=(xx-l[:,None])/np.maximum(r-l,1)[:,None]; sx=pl+u*(pr-pl); sy=yp; use=(u>-.01)&(u<1.01)&(yy<286)
    o=cv2.remap(im,(sx*k5).astype(np.float32),(sy*k5).astype(np.float32),cv2.INTER_CUBIC,borderMode=cv2.BORDER_REPLICATE); v_=o.copy(); v_[~use]=v_[~use]//2; v_[cv2.morphologyEx(mod.astype(np.uint8),cv2.MORPH_GRADIENT,np.ones((3,3)))>0]=(0,0,255); cv2.imwrite(f'bv/ws_{k}_v.jpg',np.hstack([im,v_]))
    er=cv2.erode((use&mod).astype(np.uint8),np.ones((5,5))); o=fill(o.astype(np.float32),er); p=px(X,k,W).astype(np.float32); c=cv2.remap(o,p[...,0]-.5,p[...,1]-.5,cv2.INTER_CUBIC).clip(0,255); f=np.abs(n[...,0]) if k=='side' else np.clip(n[...,2],0,1); w=np.clip((f-(.12 if k=='side' else .30))/.7,0,1); uw=cv2.remap(use.astype(np.float32),p[...,0]-.5,p[...,1]-.5,cv2.INTER_LINEAR)
    w=np.maximum(w,.04) if k=='side' else w*uw*1.6
    w=(w*m).astype(np.float32); lg=np.log(np.maximum(skin.s2l(c),4e-3)); y=lg@LW; ch=lg-y[...,None]; vd=w>.1; md=np.percentile(y[vd],55); y2=np.clip(y-md,-2.6,.35); lo=G(y2*vd,60)/np.maximum(G(vd,60),1e-2); y2=y2-lo*.35; cs.append(skin.l2s(np.exp(ts+(ch-np.median(ch[vd],0))*.4+y2[...,None]*1.15))); ws.append(w); print(k,'割合',vd.sum()/m.sum())
al=mband(cs,[w**2.2 for w in ws],4); s=sum(ws); bot=(X[...,2]<.03)&(n[...,2]<-.45)&m; al=np.where(bot[...,None],np.array([150.,152.,154.]),al); al=np.clip(fill(al,(s>.01)&m),0,255); 
# くつ下と内がわ
p=px(X,'side',500); sc_=I(p[...,0],[272,283,297,320,350,380,400,425,440],[204,204,219,231,237,232,223,209,211]); sock=(p[...,1]<sc_-1.5)&m&(p[...,0]>283); sg=src.mean(-1); hp_=np.clip((sg-G(sg,8))/np.maximum(G(sg,8),8),-.3,.3); hl=(np.clip((n[...,1]-.35)/.3,0,1)*np.clip((X[...,2]-.04)/.006,0,1))[...,None]; al=al*(1-hl)+np.array([204.,207.,210.])*hl # かかと
al=np.where(sock[...,None],np.array([196.,198.,200.])*(1+hp_[...,None]*.5),al); inn=m&~sock&(p[...,0]>283)&(p[...,0]<446)&(n[...,2]>.5)&(p[...,1]>240)&(np.abs(X[...,0]-C[0])<.03); al=np.where(inn[...,None],np.array([150.,152.,155.]),al); al=np.clip(fill(al,m),0,255); cv2.imwrite('shoe_alb.png',al)
L=np.log(al.mean(-1)+15); h=np.clip(G(L,.7)-G(L,7),-.3,.3)*m; dx=cv2.Sobel(h,cv2.CV_32F,1,0,ksize=3)*r_*1.2; dy=cv2.Sobel(h,cv2.CV_32F,0,1,ksize=3)*r_*1.2; q=np.stack([-dx,dy,np.ones_like(dx)],-1); q/=np.linalg.norm(q,axis=-1,keepdims=True); cv2.imwrite('shoe_nrm.png',((q*.5+.5)*255).astype(np.uint8)[...,::-1])
