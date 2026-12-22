<?php
class Model_Tarif extends Zend_Db_Table
{

    protected $_name = 'rate_zone';
    protected $_primary = array('zone_id','year_r','month_r');

    public function fetchEntries($dts)
    {
        $sql = $this->getAdapter()->select()
		                  ->from( $this->_name)
                                  ->where('month_r = ?',date('m',strtotime($dts)))
                                  ->where('year_r = ?',date('Y',strtotime($dts)))
                                  ->order('zone_id');
	//echo $sql->__toString(); 
        return $this->getAdapter()->query($sql)->fetchAll();

    }
}