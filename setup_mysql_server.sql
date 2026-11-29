-- Run this ONCE on the SERVER PC (the PC that keeps the data), logged in to MySQL as root.
-- (HeidiSQL, phpMyAdmin, or the mysql command line all work.)
-- Change CHANGE_THIS_PASSWORD to a password of your own and remember it:
-- you type it on the program's connection screen on both PCs.

CREATE DATABASE IF NOT EXISTS estatedb CHARACTER SET utf8mb4;
CREATE USER IF NOT EXISTS 'tea'@'%' IDENTIFIED BY 'CHANGE_THIS_PASSWORD';
GRANT ALL PRIVILEGES ON estatedb.* TO 'tea'@'%';
FLUSH PRIVILEGES;
