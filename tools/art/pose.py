"""Met l'enfant en selle par cinématique inverse (même calcul que le script Unity)."""
import bpy, math
from mathutils import Vector as V, Matrix, Quaternion
import bike as B
def upd(): bpy.context.view_layer.update()
def aim(arm, b, d):
    p = arm.pose.bones[b]; m = p.matrix.copy(); q = (m.to_3x3() @ V((0, 1, 0))).rotation_difference(V(d)); p.matrix = Matrix.Translation(m.translation) @ (q.to_matrix() @ m.to_3x3()).to_4x4(); upd()
def two(arm, a, b, c, tgt, pole):
    p = arm.pose.bones; A = p[a].head.copy(); l1 = p[a].bone.length if (p[b].head - p[a].tail).length < .01 else (p[b].head - p[a].head).length; l2 = (p[c].head - p[b].head).length; l1 = (p[b].head - p[a].head).length
    d = V(tgt) - A; D = min(d.length, l1 + l2 - .002); n = d.normalized(); po = V(pole) - A; po = (po - n * po.dot(n)).normalized(); x = (l1 * l1 + D * D - l2 * l2) / (2 * D); h = math.sqrt(max(0, l1 * l1 - x * x)); K = A + n * x + po * h
    aim(arm, a, K - A); aim(arm, b, A + n * D - K)
def ride(arm, V0, crank=.6, lean=.62, look=0):
    p = arm.pose.bones; pel = p['pelvis']; upd()
    seat = V((0, .215, .775)); m = pel.matrix.copy(); hip = (p['thigh_l'].head + p['thigh_r'].head) / 2
    pel.matrix = Matrix.Translation(seat + V((0, 0, .075))) @ Matrix.Rotation(lean * .45, 4, 'X') @ Matrix.Translation(-hip) @ m; upd()
    for b, a in (('spine_01', .16), ('spine_02', .2), ('spine_03', .16), ('neck_01', -.42), ('head', -.42)):
        q = p[b]; q.matrix = Matrix.Translation(q.head) @ Matrix.Rotation(a, 4, 'X') @ Matrix.Rotation(look if b == 'head' else 0, 4, 'Z') @ Matrix.Translation(-q.head) @ q.matrix; upd()
    # bras plus courts : on penche le buste jusqu'à ce que la main atteigne la poignée
    for _ in range(12):
        reach = (p['lowerarm_l'].head - p['upperarm_l'].head).length + (p['hand_l'].head - p['lowerarm_l'].head).length
        if max((V((g * .245, -.24, .837)) - p['upperarm_' + s].head).length for s, g in (('l', 1), ('r', -1))) < reach * .95: break
        q = p['spine_01']; q.matrix = Matrix.Translation(q.head) @ Matrix.Rotation(.05, 4, 'X') @ Matrix.Translation(-q.head) @ q.matrix; upd()
        q = p['neck_01']; q.matrix = Matrix.Translation(q.head) @ Matrix.Rotation(-.05, 4, 'X') @ Matrix.Translation(-q.head) @ q.matrix; upd()
    for s, sg in (('l', 1), ('r', -1)):
        a = crank + (0 if sg > 0 else math.pi); ped = B.BB + V((sg * .112, -.13 * math.sin(a), .13 * math.cos(a)))
        an = p['foot_' + s].head; ball = p['ball_' + s].head; dv = V((0, -(ball - an).length * .92, 0))
        two(arm, 'thigh_' + s, 'calf_' + s, 'foot_' + s, ped + V((0, .085, .092)), V((sg * .13, -3, 1.2)))
        aim(arm, 'foot_' + s, V((0, -.105, -.072)))
        g = V((sg * .245, -.302, .815)); two(arm, 'upperarm_' + s, 'lowerarm_' + s, 'hand_' + s, g + V((0, .062, .022)), V((sg * 1.4, .5, .5)))
        aim(arm, 'hand_' + s, V((-sg * .10, -1, .10)))
        h = p['hand_' + s]; # paume vers le bas
        for f in ('index', 'middle', 'ring', 'pinky'):
            for k, d in ((1, V((0, -1, -.35))), (2, V((0, -.15, -1))), (3, V((0, .9, -.5)))): aim(arm, f'{f}_0{k}_{s}', d)
        for k, d in ((1, V((-sg * .5, -.6, -.45))), (2, V((-sg * .1, -.6, -.8))), (3, V((sg * .1, -.2, -1)))): aim(arm, f'thumb_0{k}_{s}', d)
    return arm
