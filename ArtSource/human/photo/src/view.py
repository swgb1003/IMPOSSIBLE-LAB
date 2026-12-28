import numpy as np
def procr(A,B,w=None,scale=False):  # B ≈ s R A + t
    w=np.ones(len(A)) if w is None else w; w=w/w.sum(); a=(A*w[:,None]).sum(0); b=(B*w[:,None]).sum(0); C=((B-b)*w[:,None]).T@(A-a); U,S,Vt=np.linalg.svd(C); D=np.diag([1,1,np.sign(np.linalg.det(U@Vt))]); R=U@D@Vt
    s=(S*np.diag(D)).sum()/((A-a)**2*w[:,None]).sum() if scale else 1.; return s,R,b-s*R@a
class View:
    # X_cam = s R X + t、画素 = f X/Z + c
    def __init__(s,R,t,f,c,wh,sc=1.): s.R,s.t,s.f,s.c,s.wh,s.sc=R,t,f,np.array(c,float),wh,sc
    def cam(s,X): return s.sc*X@s.R.T+s.t
    def px(s,X,k=1.): Y=s.cam(X); return (s.f*Y[...,:2]/Y[...,2:]+s.c)*k,Y[...,2]
    def dirs(s,X):  # 点から見たカメラの向き（頭の座標）
        c=-s.R.T@s.t/s.sc; d=c-X; return d/np.linalg.norm(d,axis=-1,keepdims=True)
def from_fit(npz,i,src,headw):  # src: 使う頭（動かしていない形）
    v,p=npz[f'v{i}'],npz[f'p{i}']; A=np.stack([v[:,0]/v[:,2],np.ones(len(v))],1); fx,cx=np.linalg.lstsq(A,p[:,0],rcond=None)[0]; A=np.stack([v[:,1]/v[:,2],np.ones(len(v))],1); fy,cy=np.linalg.lstsq(A,p[:,1],rcond=None)[0]
    sc,R,t=procr(src,v,headw,scale=True); return View(R,t,(fx+fy)/2,(cx,cy),npz[f'wh{i}'],sc)
