<?php
class Model_Voltage extends Zend_Db_Table
{

    protected $_name = 'devices';
    protected $_primary = 'device_id';
 

    public function fetchDevEntries($dts = null)
    {
      /*SELECT dev.device_id, dev.caption,dev.addr,dev.com_port, COUNT(er.device_id)
        FROM devices as dev  
        LEFT JOIN `errors` as er ON er.device_id = dev.device_id 
        GROUP by dev.device_id 
	ORDER BY dev.caption       */
$sql = "select a.device_id,a.caption,
      (select u1
		  from u1 b
        where a.device_id = b.device_id and (b.datetimestamp >= '".$dts." 00:00:00' and b.datetimestamp <'".$dts." 00:30:00') limit 1
        ) as u1,
         (select u1
		  from u1 b
        where a.device_id = b.device_id and (b.datetimestamp >= '".$dts." 00:30:00' and b.datetimestamp <'".$dts." 01:00:00') limit 1
        ) as u2,
        (select u1
		  from u1 b
        where a.device_id = b.device_id and (b.datetimestamp >= '".$dts." 01:00:00' and b.datetimestamp <'".$dts." 01:30:00') limit 1
        ) as u3,
        (select u1
		  from u1 b
        where a.device_id = b.device_id and (b.datetimestamp >='".$dts." 01:30:00' and b.datetimestamp <'".$dts." 02:00:00') limit 1
        ) as u4,
         (select u1
		  from u1 b
        where a.device_id = b.device_id and (b.datetimestamp >= '".$dts." 02:00:00' and b.datetimestamp <'".$dts." 02:30:00') limit 1
        ) as u5,
        (select u1
		  from u1 b
        where a.device_id = b.device_id and (b.datetimestamp >= '".$dts." 02:30:00' and b.datetimestamp <'".$dts." 03:00:00') limit 1
        ) as u6,
           (select u1
		  from u1 b
        where a.device_id = b.device_id and (b.datetimestamp >= '".$dts." 03:00:00' and b.datetimestamp <'".$dts." 03:30:00') limit 1
        ) as u7,
         (select u1
		  from u1 b
        where a.device_id = b.device_id and (b.datetimestamp >= '".$dts." 03:30:00' and b.datetimestamp <'".$dts." 04:00:00') limit 1
        ) as u8,
        (select u1
		  from u1 b
        where a.device_id = b.device_id and (b.datetimestamp >= '".$dts." 04:00:00' and b.datetimestamp <'".$dts." 04:30:00') limit 1
        ) as u9,
           (select u1
		  from u1 b
        where a.device_id = b.device_id and (b.datetimestamp >= '".$dts." 04:30:00' and b.datetimestamp <'".$dts." 05:00:00') limit 1
        ) as u10,
         (select u1
		  from u1 b
        where a.device_id = b.device_id and (b.datetimestamp >= '".$dts." 05:00:00' and b.datetimestamp <'".$dts." 05:30:00') limit 1
        ) as u11,
        (select u1
		  from u1 b
        where a.device_id = b.device_id and (b.datetimestamp >= '".$dts." 05:30:00' and b.datetimestamp <'".$dts." 06:00:00') limit 1
        ) as u12,
             (select u1
		  from u1 b
        where a.device_id = b.device_id and (b.datetimestamp >= '".$dts." 06:00:00' and b.datetimestamp <'".$dts." 06:30:00') limit 1
        ) as u13,
         (select u1
		  from u1 b
        where a.device_id = b.device_id and (b.datetimestamp >= '".$dts." 06:30:00' and b.datetimestamp <'".$dts." 07:00:00') limit 1
        ) as u14,
        (select u1
		  from u1 b
        where a.device_id = b.device_id and (b.datetimestamp >= '".$dts." 07:00:00' and b.datetimestamp <'".$dts." 07:30:00') limit 1
        ) as u15,
        (select u1
		  from u1 b
        where a.device_id = b.device_id and (b.datetimestamp >='".$dts." 07:30:00' and b.datetimestamp <'".$dts." 08:00:00') limit 1
        ) as u16,
         (select u1
		  from u1 b
        where a.device_id = b.device_id and (b.datetimestamp >= '".$dts." 08:00:00' and b.datetimestamp <'".$dts." 08:30:00') limit 1
        ) as u17,
        (select u1
		  from u1 b
        where a.device_id = b.device_id and (b.datetimestamp >= '".$dts." 08:30:00' and b.datetimestamp <'".$dts." 09:00:00') limit 1
        ) as u18,
           (select u1
		  from u1 b
        where a.device_id = b.device_id and (b.datetimestamp >= '".$dts." 09:00:00' and b.datetimestamp <'".$dts." 09:30:00') limit 1
        ) as u19,
         (select u1
		  from u1 b
        where a.device_id = b.device_id and (b.datetimestamp >= '".$dts." 09:30:00' and b.datetimestamp <'".$dts." 10:00:00') limit 1
        ) as u20,
        (select u1
		  from u1 b
        where a.device_id = b.device_id and (b.datetimestamp >= '".$dts." 10:00:00' and b.datetimestamp <'".$dts." 10:30:00') limit 1
        ) as u21,
           (select u1
		  from u1 b
        where a.device_id = b.device_id and (b.datetimestamp >= '".$dts." 10:30:00' and b.datetimestamp <'".$dts." 11:00:00') limit 1
        ) as u22,
         (select u1
		  from u1 b
        where a.device_id = b.device_id and (b.datetimestamp >= '".$dts." 11:00:00' and b.datetimestamp <'".$dts." 11:30:00') limit 1
        ) as u23,
        (select u1
		  from u1 b
        where a.device_id = b.device_id and (b.datetimestamp >= '".$dts." 11:30:00' and b.datetimestamp <'".$dts." 12:00:00') limit 1
        ) as u24,
         (select u1
		  from u1 b
        where a.device_id = b.device_id and (b.datetimestamp >= '".$dts." 12:00:00' and b.datetimestamp <'".$dts." 12:30:00') limit 1
        ) as u25,
         (select u1
		  from u1 b
        where a.device_id = b.device_id and (b.datetimestamp >= '".$dts." 12:30:00' and b.datetimestamp <'".$dts." 13:00:00') limit 1
        ) as u26,
        (select u1
		  from u1 b
        where a.device_id = b.device_id and (b.datetimestamp >= '".$dts." 13:00:00' and b.datetimestamp <'".$dts." 13:30:00') limit 1
        ) as u27,
        (select u1
		  from u1 b
        where a.device_id = b.device_id and (b.datetimestamp >='".$dts." 13:30:00' and b.datetimestamp <'".$dts." 14:00:00') limit 1
        ) as u28,
         (select u1
		  from u1 b
        where a.device_id = b.device_id and (b.datetimestamp >= '".$dts." 14:00:00' and b.datetimestamp <'".$dts." 14:30:00') limit 1
        ) as u29,
        (select u1
		  from u1 b
        where a.device_id = b.device_id and (b.datetimestamp >= '".$dts." 14:30:00' and b.datetimestamp <'".$dts." 15:00:00') limit 1
        ) as u30,
           (select u1
		  from u1 b
        where a.device_id = b.device_id and (b.datetimestamp >= '".$dts." 15:00:00' and b.datetimestamp <'".$dts." 15:30:00') limit 1
        ) as u31,
         (select u1
		  from u1 b
        where a.device_id = b.device_id and (b.datetimestamp >= '".$dts." 15:30:00' and b.datetimestamp <'".$dts." 16:00:00') limit 1
        ) as u32,
        (select u1
		  from u1 b
        where a.device_id = b.device_id and (b.datetimestamp >= '".$dts." 16:00:00' and b.datetimestamp <'".$dts." 16:30:00') limit 1
        ) as u33,
           (select u1
		  from u1 b
        where a.device_id = b.device_id and (b.datetimestamp >= '".$dts." 16:30:00' and b.datetimestamp <'".$dts." 17:00:00') limit 1
        ) as u34,
         (select u1
		  from u1 b
        where a.device_id = b.device_id and (b.datetimestamp >= '".$dts." 17:00:00' and b.datetimestamp <'".$dts." 17:30:00') limit 1
        ) as u35,
        (select u1
		  from u1 b
        where a.device_id = b.device_id and (b.datetimestamp >= '".$dts." 17:30:00' and b.datetimestamp <'".$dts." 18:00:00') limit 1
        ) as u36,
             (select u1
		  from u1 b
        where a.device_id = b.device_id and (b.datetimestamp >= '".$dts." 18:00:00' and b.datetimestamp <'".$dts." 18:30:00') limit 1
        ) as u37,
         (select u1
		  from u1 b
        where a.device_id = b.device_id and (b.datetimestamp >= '".$dts." 18:30:00' and b.datetimestamp <'".$dts." 19:00:00') limit 1
        ) as u38,
        (select u1
		  from u1 b
        where a.device_id = b.device_id and (b.datetimestamp >= '".$dts." 19:00:00' and b.datetimestamp <'".$dts." 19:30:00') limit 1
        ) as u39,
        (select u1
		  from u1 b
        where a.device_id = b.device_id and (b.datetimestamp >='".$dts." 19:30:00' and b.datetimestamp <'".$dts." 20:00:00') limit 1
        ) as u40,
         (select u1
		  from u1 b
        where a.device_id = b.device_id and (b.datetimestamp >= '".$dts." 20:00:00' and b.datetimestamp <'".$dts." 20:30:00') limit 1
        ) as u41,
        (select u1
		  from u1 b
        where a.device_id = b.device_id and (b.datetimestamp >= '".$dts." 20:30:00' and b.datetimestamp <'".$dts." 21:00:00') limit 1
        ) as u42,
           (select u1
		  from u1 b
        where a.device_id = b.device_id and (b.datetimestamp >= '".$dts." 21:00:00' and b.datetimestamp <'".$dts." 21:30:00') limit 1
        ) as u43,
         (select u1
		  from u1 b
        where a.device_id = b.device_id and (b.datetimestamp >= '".$dts." 21:30:00' and b.datetimestamp <'".$dts." 22:00:00') limit 1
        ) as u44,
        (select u1
		  from u1 b
        where a.device_id = b.device_id and (b.datetimestamp >= '".$dts." 22:00:00' and b.datetimestamp <'".$dts." 22:30:00') limit 1
        ) as u45,
           (select u1
		  from u1 b
        where a.device_id = b.device_id and (b.datetimestamp >= '".$dts." 22:30:00' and b.datetimestamp <'".$dts." 23:00:00') limit 1
        ) as u46,
         (select u1
		  from u1 b
        where a.device_id = b.device_id and (b.datetimestamp >= '".$dts." 23:00:00' and b.datetimestamp <'".$dts." 23:30:00') limit 1
        ) as u47,
        (select u1
		  from u1 b
        where a.device_id = b.device_id and (b.datetimestamp >= '".$dts." 23:30:00' and b.datetimestamp <'".$dts." 23:59:59') limit 1
        ) as u48
from devices a 
where a.device_id in (SELECT params.device_id as device_id FROM params,tags WHERE params.tag_id = tags.Id AND DATA = 'u1')
order by a.order"; 
//        $sql = $this->getAdapter()->select()
//		                  ->from(array('dev' => $this->_name));
                        
//	echo $sql->__toString(); 
//	Zend_Debug::dump($this->getAdapter()->query($sql)->fetchAll(),'ddd');
        return $this->getAdapter()->query($sql)->fetchAll();

    }

}
 