/// @function scr_move_and_collide(solid_obj)
function scr_move_and_collide(_solid_obj) {
    if (place_meeting(x + hspd, y, _solid_obj)) {
        while (!place_meeting(x + sign(hspd), y, _solid_obj)) {
            x += sign(hspd);
        }
        hspd = 0;
    }
    x += hspd;

    if (place_meeting(x, y + vspd, _solid_obj)) {
        while (!place_meeting(x, y + sign(vspd), _solid_obj)) {
            y += sign(vspd);
        }
        vspd = 0;
    }
    y += vspd;
}
