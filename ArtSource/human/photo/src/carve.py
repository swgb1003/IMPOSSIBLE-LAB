# 髪のふくらみ：頭の皮を外へ押し出し、写真の輪郭に合わせる
import numpy as np, cv2, view, hairmask
from scipy import sparse as sp
from scipy.sparse.linalg import spsolve
import ras
g=np.load('gh.npz'); VN=list(g['VN']); T=g['T']
def G(n): return g['VG'][VN.index(n)]>.5
def lap(T,n):
    i=np.concatenate([T[:,0],T[:,1],T[:,2]]); j=np.concatenate([T[:,1],T[:,2],T[:,0]]); A=sp.coo_matrix((np.ones(len(i)),(i,j)),(n,n)).tocsr(); A=((A+A.T)>0).astype(float); d=np.asarray(A.sum(1)).ravel(); return sp.diags(1/np.maximum(d,1))@A-sp.eye(n),A
def samp(im,p): return cv2.remap(im.astype(np.float32),p[:,0].astype(np.float32)-.5,p[:,1].astype(np.float32)-.5,cv2.INTER_LINEAR,borderMode=cv2.BORDER_REPLICATE).ravel()
def carve(V,views,hairw,cap=.06,step=.001,smooth=30.):
    # views: [(View, 人の範囲の画像, 倍率, 信じる度合い)]
    n=len(V); N=ras.vnormals(V,T); hs=np.arange(0,cap,step); hi=np.full(n,cap); data=np.zeros(n); wt=np.zeros(n)
    for vw,mask,k,tr in views:
        sd=cv2.distanceTransform(mask.astype(np.uint8),cv2.DIST_L2,5)-cv2.distanceTransform((~mask).astype(np.uint8),cv2.DIST_L2,5)
        S=np.stack([samp(sd,vw.px(V+h*N,k)[0]) for h in hs],1); inside=S>0
        first=np.where(inside.all(1),len(hs),np.argmin(inside,1)); h=np.minimum(first*step,cap)
        c=np.abs((N*vw.dirs(V)).sum(1)); lim=first<len(hs); hi=np.where(lim&(h>0),np.minimum(hi,h+.004),hi)
        w=tr*np.exp(-(c/.18)**2)*lim*hairw; data+=w*h; wt+=w
    L,A=lap(T,n); m=np.where(wt>1e-3,data/np.maximum(wt,1e-9),0)
    bnd=(1-hairw)**2*50; M=smooth*(L.T@L)+sp.diags(np.minimum(wt,3)+bnd+1e-6); x=spsolve(M.tocsc(),np.minimum(wt,3)*m)
    for _ in range(8):  # 上限を越えたら戻す
        ov=x>hi; P=np.where(ov,20,0.); x=spsolve((M+sp.diags(P)).tocsc(),np.minimum(wt,3)*m+P*hi)
    return np.clip(x,0,cap)*np.clip(hairw*1.5,0,1),wt,m,N

def carve2(V,views,hairw,fr,cap=.045,step=.001,smooth=4.):
    # 前髪（fr）は前（+z）へ押し出し、輪郭の内側いっぱいまでふくらませる
    n=len(V); N=ras.vnormals(V,T); D=N*(1-fr[:,None])+fr[:,None]*(N*.35+np.array([0,.15,.9])); D/=np.linalg.norm(D,axis=1,keepdims=True)
    hs=np.arange(0,cap,step); hi=np.full(n,cap); data=np.zeros(n); wt=np.zeros(n)
    for vw,mask,k,tr in views:
        sd=cv2.distanceTransform(mask.astype(np.uint8),cv2.DIST_L2,5)-cv2.distanceTransform((~mask).astype(np.uint8),cv2.DIST_L2,5)
        S=np.stack([samp(sd,vw.px(V+h*D,k)[0]) for h in hs],1); inside=S>0
        first=np.where(inside.all(1),len(hs),np.argmin(inside,1)); h=np.minimum(first*step,cap); lim=first<len(hs)
        c=np.abs((N*vw.dirs(V)).sum(1)); hi=np.where(lim&(h>0),np.minimum(hi,h+.002),hi); w=tr*np.exp(-(c/.18)**2)*lim*hairw*(1-fr); data+=w*h; wt+=w
    q=fr*(hi<cap-.002)*.35; data+=q*hi; wt+=q
    L,A=lap(T,n); m=np.where(wt>1e-3,data/np.maximum(wt,1e-9),0); W=np.minimum(wt,3); bnd=np.clip(1-hairw*1.3,0,1)**2*50; M=smooth*(L.T@L)+sp.diags(W+bnd+1e-6); x=spsolve(M.tocsc(),W*m)
    for _ in range(8): x=spsolve((M+sp.diags(np.where(x>hi,20,0.))).tocsc(),W*m+np.where(x>hi,20,0.)*hi)
    return np.clip(x,0,cap)*np.clip(hairw*2,0,1),D
