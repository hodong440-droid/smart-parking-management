// Locate a light, rectangular plate with one or two rows of dark strokes.
// Geometry filters only. These are not OCR confidence scores.
window.PlateRegion = (() => {
    function findRows(gray, stride, box, threshold) {
        const {x,y,width,height} = box;
        const inset = Math.max(1,Math.round(width * .025));
        const rows = [];
        let row;
        for (let j = Math.floor(height * .05); j < height * .95; j++) {
            const offset = (y+j)*stride+x;
            let dark = 0, strokes = 0, previous = false;
            for (let i = inset; i < width-inset; i++) {
                const ink = gray[offset+i] < threshold;
                if (ink) {
                    dark++;
                    if (!previous) strokes++;
                }
                previous = ink;
            }
            if (strokes < 3 || dark < width*.045 || dark > width*.78) continue;
            if (!row || j-row.last > Math.max(2, height*.05)) {
                row = {last:j, count:0, peak:0};
                rows.push(row);
            }
            row.last = j;
            row.count++;
            row.peak = Math.max(strokes,row.peak);
        }
        const bands = rows.filter(r=>r.count >= height*.11);
        if (bands.length === 1 && width/height >= 2 && bands[0].peak >= 7) return 1;
        if (bands.length === 2 && width/height < 2.5 && bands[1].peak >= 5) return 2;
        return 0;
    }

    function detect(source) {
        if (!source.width || !source.height) return {status:'none'};
        const scale = Math.min(1,640/Math.max(source.width,source.height));
        const sample = document.createElement('canvas');
        const w = sample.width = Math.max(1,Math.round(source.width*scale));
        const h = sample.height = Math.max(1,Math.round(source.height*scale));
        const ctx = sample.getContext('2d',{willReadFrequently:true});
        ctx.drawImage(source,0,0,w,h);
        const pixels = ctx.getImageData(0,0,w,h).data;
        const gray = new Uint8Array(w*h);
        for (let i=0; i<gray.length; i++) {
            gray[i] = (pixels[i*4]*77 + pixels[i*4+1]*150 + pixels[i*4+2]*29) >> 8;
        }

        const seen = new Uint8Array(w*h);
        const queue = new Int32Array(w*h);
        let match;
        // Reuse buffers across exposures. Stop at the second distinct candidate.
        for (const threshold of [200,135,70]) {
            seen.fill(0);
            for (let start=0; start<gray.length; start++) {
                if (seen[start] || gray[start]<threshold) continue;
                let end=0, left=w, right=0, top=h, bottom=0;
                function visit(i) {
                    if (!seen[i] && gray[i]>=threshold) {
                        queue[end++]=i;
                        seen[i]=1;
                    }
                }
                visit(start);
                for (let head=0; head<end; head++) {
                    const i=queue[head], x=i%w, y=Math.floor(i/w);
                    left=Math.min(left,x); right=Math.max(right,x);
                    top=Math.min(top,y); bottom=Math.max(bottom,y);
                    if (x>0) visit(i-1);
                    if (x+1<w) visit(i+1);
                    if (y>0) visit(i-w);
                    if (y+1<h) visit(i+w);
                }
                const width=right-left+1, height=bottom-top+1;
                if (width<64 || height<16 || width/height<1.1 || width/height>5.8 ||
                    end<width*height*.46) continue;
                const box={x:left,y:top,width,height};
                const rows=findRows(gray,w,box,threshold);
                if (!rows) continue;
                if (match) {
                    const a=match.box;
                    const overlap=Math.max(0,Math.min(right+1,a.x+a.width)-Math.max(left,a.x)) *
                        Math.max(0,Math.min(bottom+1,a.y+a.height)-Math.max(top,a.y));
                    if (overlap<.75*Math.max(width*height,a.width*a.height)) return {status:'ambiguous'};
                } else match={box,rows};
            }
        }
        if (!match) return {status:'none'};
        const {x,y,width,height}=match.box;
        const sx=source.width/w, sy=source.height/h;
        return {status:'found',rows:match.rows,box:{
            x:Math.round(x*sx),y:Math.round(y*sy),
            width:Math.round((x+width)*sx)-Math.round(x*sx),
            height:Math.round((y+height)*sy)-Math.round(y*sy)
        }};
    }

    function crop(source,{x,y,width,height}) {
        const output=document.createElement('canvas');
        output.width=960;
        output.height=Math.round(output.width*height/width);
        const ctx=output.getContext('2d');
        ctx.filter='grayscale(100%) contrast(160%)';
        ctx.drawImage(source,x,y,width,height,0,0,output.width,output.height);
        return output;
    }

    return {detect,crop};
})();
