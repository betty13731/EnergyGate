DELIMITER $$

DROP PROCEDURE IF EXISTS `SavePowerInput`$$
CREATE PROCEDURE `SavePowerInput`(
    IN p_device_id INT,
    IN p_date DATETIME,
    IN p_ap DOUBLE
)
BEGIN
    IF EXISTS (
        SELECT 1
        FROM `power`
        WHERE device_id = p_device_id
          AND datetimestamp = p_date
          AND pi = 60
    ) THEN
        UPDATE `power`
        SET ap = p_ap
        WHERE device_id = p_device_id
          AND datetimestamp = p_date
          AND pi = 60;
    ELSE
        INSERT INTO `power` (device_id, datetimestamp, pi, bad, ap, an, rp, rn)
        VALUES (p_device_id, p_date, 60, 'N', p_ap, 0, 0, 0);
    END IF;
END$$

DROP PROCEDURE IF EXISTS `SaveEnergyInput`$$
CREATE PROCEDURE `SaveEnergyInput`(
    IN p_device_id INT,
    IN p_date DATETIME,
    IN p_ap DOUBLE
)
BEGIN
    IF EXISTS (
        SELECT 1
        FROM energy
        WHERE device_id = p_device_id
          AND inquiry_datetimestamp = p_date
    ) THEN
        UPDATE energy
        SET ap = p_ap
        WHERE device_id = p_device_id
          AND inquiry_datetimestamp = p_date;
    ELSE
        INSERT INTO energy (inquiry_datetimestamp, device_id, datetimestamp, ap, an, rp, rn)
        VALUES (p_date, p_device_id, p_date, p_ap, 0, 0, 0);
    END IF;
END$$

DELIMITER ;
