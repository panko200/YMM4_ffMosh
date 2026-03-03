import { donor_data } from '__DONOR_JS_PATH__';

export function setup(args) {
    args.features = ["mv"];
}

let currentFrameCount = 0;
let donor_queue = null;

// ★最強の探索関数：JSON構造がどんなに複雑でも、MVを持つフレーム群を絶対に見つけ出す
function extractFrames(obj) {
    let result = [];
    function search(o) {
        if (Array.isArray(o)) {
            if (o.length > 0 && o[0].mv && o[0].mv.forward) {
                result = o; return true;
            }
            for (let i = 0; i < o.length; i++) {
                if (o[i] && search(o[i])) return true;
            }
        } else if (typeof o === 'object' && o !== null) {
            if (o.frames && Array.isArray(o.frames) && o.frames.length > 0 && o.frames[0].mv) {
                result = o.frames; return true;
            }
            for (let key in o) {
                if (o[key] && search(o[key])) return true;
            }
        }
        return false;
    }
    search(obj);
    return result;
}

export function glitch_frame(frame) {
    const fwd_mvs = frame.mv?.forward;
    // ★注意：動画内に動きの箱(mv)が1つも存在しないフレームはどうやっても弄れないのでスキップ
    if (!fwd_mvs) return;

    frame.mv.overflow = "truncate";

    const baseIntensity = __INTENSITY__;
    const accel = __ACCEL__;
    const intensity = Math.max(0, baseIntensity + (currentFrameCount * (accel * 0.1)));

    const smearProb = __SMEAR__ / 100.0;
    const threshold = __THRESHOLD__;
    const blend = __BLEND__ / 100.0;
    const mode = "__MODE__";
    const isHold = __HOLD__;

    // ★修正：フレーム番号のズレを無視し、動きのあるフレームから順番に消化する「キュー方式」
    let donor_fwd_mvs = null;
    if (mode === "Swap") {
        if (donor_queue === null) {
            let frames_array = extractFrames(donor_data);
            // 動きデータを持つフレームだけを抽出してリスト化
            donor_queue = frames_array.filter(f => f && f.mv && f.mv.forward);
        }

        let donor_frame = donor_queue[currentFrameCount];
        // Swap元の方が短い場合は、最後の激しい動きをループ（維持）させる
        if (!donor_frame && donor_queue.length > 0) {
            donor_frame = donor_queue[donor_queue.length - 1];
        }

        if (donor_frame && donor_frame.mv && donor_frame.mv.forward) {
            donor_fwd_mvs = donor_frame.mv.forward;
        }
    }

    currentFrameCount++;

    const height_blocks = fwd_mvs.length;
    const width_blocks = fwd_mvs[0].length;

    let donor_h = donor_fwd_mvs ? donor_fwd_mvs.length : height_blocks;
    let donor_w = donor_fwd_mvs && donor_fwd_mvs[0] ? donor_fwd_mvs[0].length : width_blocks;

    for (let i = 0; i < height_blocks; i++) {
        for (let j = 0; j < width_blocks; j++) {

            if (!fwd_mvs[i][j]) {
                try { fwd_mvs[i][j] = MV(0, 0); } catch (e) { continue; }
            }

            if (fwd_mvs[i][j]) {
                let mx = fwd_mvs[i][j][0];
                let my = fwd_mvs[i][j][1];

                let motionAmount = Math.abs(mx) + Math.abs(my);
                if (motionAmount < threshold && mx !== 0 && my !== 0) continue;

                let normX = (j / width_blocks) * 2.0 - 1.0;
                let normY = (i / height_blocks) * 2.0 - 1.0;

                let targetX = mx;
                let targetY = my;

                if (mode === "Multiply") {
                    if (mx !== 0 || my !== 0) { targetX = mx * intensity; targetY = my * Math.max(1.0, intensity * 0.5); }
                    else if (!isHold && Math.random() < smearProb) { targetY = my + (20 * intensity); }
                }
                else if (mode === "Melt") { targetX = mx * 0.5; targetY = my - (10 * intensity); }
                else if (mode === "Wind") { targetX = mx - (10 * intensity); targetY = my * 0.5; }
                else if (mode === "Bloom") {
                    if (mx !== 0 || my !== 0) { targetX = (mx > 0 ? 50 : -50) * intensity; targetY = (my > 0 ? 50 : -50) * intensity; }
                }
                else if (mode === "Explode") {
                    let angle = Math.random() * Math.PI * 2; let force = 20 * intensity;
                    targetX = Math.cos(angle) * force; targetY = Math.sin(angle) * force;
                }
                else if (mode === "Zoom") { targetX = normX * (30 * intensity); targetY = normY * (30 * intensity); }
                else if (mode === "ZoomOut") { targetX = -normX * (30 * intensity); targetY = -normY * (30 * intensity); }
                else if (mode === "Wave") { targetX = Math.sin(currentFrameCount * 0.2 + normY * 5.0) * (20 * intensity); targetY = my * 0.5; }
                else if (mode === "WaveV") { targetX = mx * 0.5; targetY = Math.sin(currentFrameCount * 0.2 + normX * 5.0) * (20 * intensity); }
                else if (mode === "Spatial") { targetX = normX * (40 * intensity); targetY = my * 0.5; }
                else if (mode === "Swap") {
                    if (donor_fwd_mvs) {
                        let d_i = Math.floor((i / height_blocks) * donor_h);
                        let d_j = Math.floor((j / width_blocks) * donor_w);

                        if (donor_fwd_mvs[d_i] && donor_fwd_mvs[d_i][d_j]) {
                            // ★ついにSwap元の動きを確実に移植！
                            targetX = donor_fwd_mvs[d_i][d_j][0] * intensity;
                            targetY = donor_fwd_mvs[d_i][d_j][1] * intensity;
                        } else { targetX = 0; targetY = 0; }
                    } else { targetX = 0; targetY = 0; }
                }

                if (isHold) { mx = 0; my = 0; }

                fwd_mvs[i][j][0] = Math.round((mx * (1.0 - blend)) + (targetX * blend));
                fwd_mvs[i][j][1] = Math.round((my * (1.0 - blend)) + (targetY * blend));
            }
        }
    }
}