import numpy as np, view, sys
from scipy.optimize import least_squares
from scipy.spatial.transform import Rotation as Ro
g=np.load('gh.npz'); VN=list(g['VN'])
def back_view(X,WH=768):
    ear=g['VG'][VN.index('ears')]>.5; L=X[ear&(X[:,0]>0)]; Rr=X[ear&(X[:,0]<0)]; f=85/36*WH
    tgt=np.array([[206,272],[191,312],[232,393],[561,276],[577,313],[526,396]],float)
    base=np.diag([-1.,-1,1.])  # 後ろから：左が +x、下が -y、奥が +z
    def mk(q): return view.View(Ro.from_euler('yxz',q[:3]).as_matrix()@base,q[3:6],f,(WH/2,WH/2),np.array([WH,WH]))
    def res(q):
        v=mk(q); r=[]
        for P,o,sx in((L,0,1),(Rr,3,-1)):
            p=v.px(P)[0]; a=p[np.argmin(p[:,1])]; b=p[np.argmin(p[:,0]*sx)]; c=p[np.argmax(p[:,1])]; r+=[(a[1]-tgt[o,1]),(b[0]-tgt[o+1,0])*1.5,(b[1]-tgt[o+1,1])*.2,(c[1]-tgt[o+2,1]),(c[0]-tgt[o+2,0])*.3,(a[0]-tgt[o,0])*.3]
        return np.array(r+[q[1]*60,q[0]*20])
    q=np.array([0,0,0,0,.25,.95+0.]); q[4]=0.27+.0; best=None
    for z in(.85,.95,1.05):
        s=least_squares(res,[0,0,0,0,X[:,1].mean(),z],x_scale=[.05,.05,.05,.02,.02,.05],diff_step=1e-4)
        if best is None or s.cost<best.cost: best=s
    return mk(best.x),best
if __name__=='__main__':
    d=np.load('mv.npz'); v,s=back_view(d['neutral']); print(s.x.round(3),s.cost.round(1),res if 0 else s.fun.round(1))
    X=d['neutral']; p,z=v.px(X); np.savez('mvb.npz',p0=p,v0=v.cam(X),wh0=v.wh)
