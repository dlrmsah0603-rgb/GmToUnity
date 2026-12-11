/// @description Player movement
var _move = keyboard_check(vk_right) - keyboard_check(vk_left);
hspd = _move * move_speed;
vspd += grav;

if (keyboard_check_pressed(vk_space) && place_meeting(x, y + 1, obj_wall)) {
    vspd = jump_speed;
    alarm[0] = 30;
}

scr_move_and_collide(obj_wall);
