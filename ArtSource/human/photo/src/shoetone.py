# 靴の画像の仕上げ：実験場の明るい光で白く飛ばないように落とし、ひも・縫い目・底の線をはっきりさせる。 shoetone.py 入力 出力 高さの画像
import numpy as np, cv2, sys, ras
a=cv2.imread(sys.argv[1]).astype(np.float32); R=a.shape[0]; r=R/1024; G=lambda x,s:cv2.GaussianBlur(x.astype(np.float32),(0,0),s*r)
Pz=np.load('rest.npz'); V=Pz['shoes05_l/v']; T=Pz['shoes05_l/t']; U=Pz['shoes05_l/uv']; P2=np.stack([U[...,0]*R,(1-U[...,1])*R],-1); i,b,_=ras.raster(P2,np.zeros(P2.shape[:2]),R,R); X=ras.interp(i,b,V[T]); m=i>=0
q=V[np.argsort(V[:,1])][:,1:]; H=[] # 横から見た底の輪郭（下側の凸な線）
for p in q:
    while len(H)>1 and (H[-1][0]-H[-2][0])*(p[1]-H[-2][1])-(H[-1][1]-H[-2][1])*(p[0]-H[-2][0])<=0: H.pop()
    H.append(p)
H=np.array(H); z=X[...,2]-np.interp(X[...,1],H[:,0],H[:,1])
sole=np.where(m,np.clip((.0215-z)/.0015,0,1),0); print('底の高さ',np.percentile(z[m],[1,50,99]).round(3),'底の割合',(sole>.5).sum()/m.sum())
L=np.log(a.mean(-1)+8); lo=G(L,16); hi=L-lo; hi=np.where(hi<0,hi*3.6,hi*1.2); hi=np.clip(hi,-1.9,.2)
Y=np.exp(np.log(158.)+(lo-np.log(208.))*.9+hi)*(1-sole*.26); line=np.exp(-((z-.0215)/.0011)**2)*m; Y*=1-line*.55
ch=a/np.maximum(a.mean(-1,keepdims=True),1); g=G(np.random.default_rng(3).normal(0,1,(R,R)),1.1); g/=g.std(); o=Y[...,None]*(1+(ch-1)*.5)*np.array([.99,1.,1.005])*(1+g[...,None]*.012)
cv2.imwrite(sys.argv[2],np.clip(o,0,255).astype(np.uint8))
h=np.clip((G(L,.8)-G(L,9))*1.6,-.45,.3)-line*.25+g*.004; dx=cv2.Sobel(h.astype(np.float32),cv2.CV_32F,1,0,ksize=3)*r*2.0; dy=cv2.Sobel(h.astype(np.float32),cv2.CV_32F,0,1,ksize=3)*r*2.0
q=np.stack([-dx,dy,np.ones_like(dx)],-1); q/=np.linalg.norm(q,axis=-1,keepdims=True); cv2.imwrite(sys.argv[3],((q*.5+.5)*255).round().astype(np.uint8)[...,::-1])
